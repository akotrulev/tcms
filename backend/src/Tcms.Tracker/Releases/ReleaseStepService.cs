using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Packs;
using Tcms.Tracker.Releases.Runs;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The production mark, its undoing and the close of cut releases (plan 043). Each costs <c>project:contribute</c> and a
/// signed-in person, runs in one transaction, and writes nothing until every release it names passed every check.
/// </summary>
/// <remarks>
/// Locks in this order: the stacks (share), the named releases for update in id order, which a verdict waits behind; a close
/// then takes each stack's open release (the membership lock) and the releases' issues.
/// </remarks>
internal sealed partial class ReleaseStepService(
    TcmsDbContext db,
    ReleaseStepGate gate,
    ReleaseContentsReader reader,
    IssueNeedReader needReader,
    TrackerAudit audit,
    IOutbox outbox,
    ICompanyContext companyContext,
    TimeProvider time,
    ILogger<ReleaseStepService> logger)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>One locked release that passed its own checks, with the issues they were judged on.</summary>
    private sealed record Checked(ReleaseRow Release, ReleaseIssues Issues, IReadOnlyList<IssueForTesting> Tested);

    public Task<TrackerGate<ReleaseStepOutcome>> MarkAsync(
        Guid userId, Guid releaseId, ReleaseStepBody? body, CancellationToken cancellationToken) =>
        TakeAsync(ReleaseStep.MarkInProduction, userId, releaseId, body, cancellationToken);

    public Task<TrackerGate<ReleaseStepOutcome>> CloseAsync(
        Guid userId, Guid releaseId, ReleaseStepBody? body, CancellationToken cancellationToken) =>
        TakeAsync(ReleaseStep.Close, userId, releaseId, body, cancellationToken);

    public Task<TrackerGate<ReleaseStepOutcome>> UnmarkAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        gate.PersonAsync(
            userId, releaseId,
            (project, _) => TracedAsync(
                TrackerTelemetry.ReleaseProductionSpan, userId, project.Id, releaseId, releases: 1,
                () => UndoAsync(userId, releaseId, cancellationToken)),
            cancellationToken);

    private Task<TrackerGate<ReleaseStepOutcome>> TakeAsync(
        ReleaseStep step, Guid userId, Guid releaseId, ReleaseStepBody? body, CancellationToken cancellationToken) =>
        gate.PersonAsync(
            userId, releaseId,
            (project, _) => TracedAsync(
                step == ReleaseStep.Close ? TrackerTelemetry.ReleaseCloseSpan : TrackerTelemetry.ReleaseProductionSpan,
                userId, project.Id, releaseId, releases: 1 + (body?.Also?.Count ?? 0),
                () => ApplyAsync(step, userId, project, releaseId, body, cancellationToken)),
            cancellationToken);

    private async Task<ReleaseStepOutcome> TracedAsync(
        string span, Guid userId, Guid projectId, Guid releaseId, int releases, Func<Task<ReleaseStepOutcome>> work)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, releaseId);
        activity?.SetTag(TrackerTelemetry.ReleasesTag, releases);
        try
        {
            var outcome = await work();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            if (outcome is ReleaseStepOutcome.Refused refused)
            {
                LogRefused(releaseId, projectId, refused.Reason.GetType().Name);
            }

            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            activity?.SetTag(TelemetryAttributes.Outcome, nameof(ReleaseStepOutcome.Stale));
            return new ReleaseStepOutcome.Stale();
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<ReleaseStepOutcome> ApplyAsync(
        ReleaseStep step,
        Guid userId,
        ProjectEntity project,
        Guid releaseId,
        ReleaseStepBody? body,
        CancellationToken cancellationToken)
    {
        if (!ReleaseStepRules.TryReadChoices(releaseId, body, out var choices, out var invalid))
        {
            return new ReleaseStepOutcome.Invalid(invalid);
        }

        var ids = choices.Select(choice => choice.ReleaseId).ToList();
        var named = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => ids.Contains(release.Id) && release.ProjectId == project.Id)
            .ToListAsync(cancellationToken);
        if (named.Count != ids.Count)
        {
            return new ReleaseStepOutcome.NotFound();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await LockAsync(step, named, cancellationToken) is not { } locked)
        {
            return new ReleaseStepOutcome.NotFound();
        }

        var stackIds = named.Select(release => release.StackId).ToList();
        var stackNames = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stackIds.Contains(stack.Id))
            .ToDictionaryAsync(stack => stack.Id, stack => stack.Name, cancellationToken);
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var passed = new List<Checked>(choices.Count);
        foreach (var choice in choices)
        {
            var release = locked[choice.ReleaseId];
            var (refusal, one) = await CheckAsync(step, release, choice, catalogue, cancellationToken);
            if (refusal is not null)
            {
                return new ReleaseStepOutcome.Refused(refusal, $"{stackNames[release.StackId]} {release.Version}");
            }

            passed.Add(one);
        }

        var needs = await needReader.ReadAsync(passed.SelectMany(one => one.Issues.AllIds()).ToList(), cancellationToken);
        var unmet = ReleaseStepRules.UnacknowledgedNeeds(needs.Links, ids.ToHashSet(), step, body?.AcknowledgedNeeds);
        if (unmet.Count > 0)
        {
            return new ReleaseStepOutcome.Refused(new StepRefusal.NeedsUnmet(unmet), null);
        }

        var now = time.GetUtcNow();
        var carried = 0;
        foreach (var one in passed)
        {
            if (step == ReleaseStep.Close)
            {
                carried += await CloseOneAsync(userId, one, catalogue, now, cancellationToken);
            }
            else
            {
                Mark(userId, one.Release, now);
            }
        }

        if (step == ReleaseStep.Close)
        {
            await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        Count(step, passed, carried);

        var views = new List<ReleaseContents>(passed.Count);
        foreach (var one in passed)
        {
            views.Add(await reader.ReadAsync(one.Release, cancellationToken));
        }

        return new ReleaseStepOutcome.Stepped(new ReleaseStepResult(views));
    }

    /// <returns>The releases read again under their locks, tracked, by id; null when one is gone.</returns>
    private async Task<IReadOnlyDictionary<Guid, ReleaseRow>?> LockAsync(
        ReleaseStep step, IReadOnlyList<ReleaseRow> named, CancellationToken cancellationToken)
    {
        var stackIds = named.Select(release => release.StackId).Distinct().Order().ToList();
        foreach (var stackId in stackIds)
        {
            await db.ShareStackAsync(stackId, cancellationToken);
        }

        var ids = named.Select(release => release.Id).Order().ToArray();
        foreach (var id in ids)
        {
            await db.LockReleaseAsync(id, cancellationToken);
        }

        if (step == ReleaseStep.Close)
        {
            await db.HoldMembershipAsync(stackIds, cancellationToken);
            await db.Database.ExecuteSqlAsync(
                $"SELECT id FROM issue WHERE release_id = ANY({ids}) ORDER BY id FOR NO KEY UPDATE", cancellationToken);
        }

        var locked = await db.Set<ReleaseRow>()
            .Where(release => ids.Contains(release.Id))
            .ToDictionaryAsync(release => release.Id, cancellationToken);
        return locked.Count == ids.Length ? locked : null;
    }

    private async Task<(StepRefusal? Refusal, Checked Release)> CheckAsync(
        ReleaseStep step, ReleaseRow release, StepChoice choice, IssueCatalogue catalogue, CancellationToken cancellationToken)
    {
        var issues = await ReleaseIssues.ReadAsync(db, release, cancellationToken);
        var tested = issues.ForTesting(await db.CurrentVerdictsAsync(release.Id, cancellationToken), catalogue);
        var status = Enum.Parse<ReleaseStatus>(release.Status);
        var inProduction = release.ProductionAt is not null;
        StepRefusal? refusal;
        if (step == ReleaseStep.Close)
        {
            var smoke = await db.CurrentSmokeTestRowAsync(release, cancellationToken);
            refusal = ReleaseStepRules.CloseRefusal(
                status,
                release.Version,
                inProduction,
                smoke is null ? null : Enum.Parse<SmokeTestResult>(smoke.Result),
                TestStateRules.TestingOf(tested).MustTestBlocking);
        }
        else
        {
            refusal = ReleaseStepRules.MarkRefusal(status, release.Version, inProduction);
        }

        return (refusal ?? ReleaseStepRules.ListRefusal(choice.UnpassedKeys, tested), new Checked(release, issues, tested));
    }

    private void Mark(Guid userId, ReleaseRow release, DateTimeOffset now)
    {
        release.MarkInProduction(userId, now);
        Record(userId, release, "release.marked_in_production", new JsonObject { ["version"] = release.Version }, now);
    }

    /// <summary>Closes one release and moves what did not pass, with its tasks, to the stack's open release.</summary>
    /// <returns>How many issues moved.</returns>
    private async Task<int> CloseOneAsync(
        Guid userId, Checked one, IssueCatalogue catalogue, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var release = one.Release;
        var next = await db.Set<ReleaseRow>().AsNoTracking()
            .SingleAsync(
                other => other.StackId == release.StackId && other.Status == nameof(ReleaseStatus.OPEN), cancellationToken);
        var ids = one.Tested
            .Where(issue => ReleaseStepRules.Carries(issue.State))
            .SelectMany(issue => one.Issues.Tasks[issue.Id].Select(task => task.Id).Prepend(issue.Id))
            .ToList();
        var carried = await db.LiveIssues()
            .Where(issue => ids.Contains(issue.Id))
            .OrderBy(issue => issue.KeySeq)
            .ToListAsync(cancellationToken);
        foreach (var issue in carried)
        {
            CarryOver(userId, release, next, issue, catalogue, now);
        }

        release.Close(userId, now);
        PackWriteRequests.Cancel(outbox, release.Id);
        await RunService.AbandonRunningAsync(db, release.Id, cancellationToken);
        Record(
            userId, release, "release.closed",
            new JsonObject { ["version"] = release.Version, ["carriedOver"] = carried.Count }, now);
        return carried.Count;
    }

    private void CarryOver(
        Guid userId, ReleaseRow release, ReleaseRow next, IssueRow issue, IssueCatalogue catalogue, DateTimeOffset now)
    {
        issue.CarryOver(
            next.Id, IssueCatalogue.KindOf(catalogue.Statuses[issue.StatusId]) == IssueStatusKind.DONE, userId, now);
        audit.Record(
            release.ProjectId, userId, "issue.carried_over", "issue", issue.Id,
            new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["releaseId"] = next.Id,
                ["version"] = next.Version,
                ["previousReleaseId"] = release.Id,
            },
            now);
    }

    private async Task<ReleaseStepOutcome> UndoAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockReleaseAsync(releaseId, cancellationToken);
        if (await db.Set<ReleaseRow>().SingleOrDefaultAsync(row => row.Id == releaseId, cancellationToken)
            is not { } release)
        {
            return new ReleaseStepOutcome.NotFound();
        }

        if (ReleaseStepRules.InProductionRefusal(
                Enum.Parse<ReleaseStatus>(release.Status), release.Version, release.ProductionAt is not null) is { } refused)
        {
            return new ReleaseStepOutcome.Refused(refused, null);
        }

        var now = time.GetUtcNow();
        release.UnmarkInProduction(userId, now);
        Record(userId, release, "release.production_unmarked", new JsonObject { ["version"] = release.Version }, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogUnmarked(release.Id, release.ProjectId);
        return new ReleaseStepOutcome.Unmarked(await reader.ReadAsync(release, cancellationToken));
    }

    private void Record(Guid userId, ReleaseRow release, string action, JsonObject changes, DateTimeOffset now) =>
        audit.Record(release.ProjectId, userId, action, "release", release.Id, changes, now);

    private void Count(ReleaseStep step, IReadOnlyList<Checked> releases, int carried)
    {
        if (step == ReleaseStep.Close)
        {
            TrackerTelemetry.ReleasesClosed.Add(releases.Count);
            TrackerTelemetry.IssuesCarriedOver.Add(carried);
        }

        foreach (var one in releases)
        {
            LogStepped(step, one.Release.Id, one.Release.ProjectId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Release {ReleaseId} of project {ProjectId} took the step {Step}")]
    private partial void LogStepped(ReleaseStep step, Guid releaseId, Guid projectId);

    [LoggerMessage(
        Level = LogLevel.Information, Message = "The production mark of release {ReleaseId} of project {ProjectId} was undone")]
    private partial void LogUnmarked(Guid releaseId, Guid projectId);

    [LoggerMessage(
        Level = LogLevel.Information, Message = "A step of release {ReleaseId} of project {ProjectId} was refused: {Reason}")]
    private partial void LogRefused(Guid releaseId, Guid projectId, string reason);
}
