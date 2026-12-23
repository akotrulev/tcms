using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Workflow;
using RunbookRunIssueRow = Tcms.Tracker.Persistence.RunbookRunIssue;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The verdicts on the issues of a cut release (plan 043): the ones a tester records, and the ones finishing a runbook run
/// records in its starter's name (plan 045), and the failure a returned finding records (plan 046). Writing one by hand costs <c>project:contribute</c> and a signed-in person;
/// reading the history costs <c>project:contribute</c> alone.
/// </summary>
/// <remarks>
/// Each write locks the release row before it reads the current verdict, so two testers take turns and the second is told the
/// verdict changed. A verdict is added and nothing is overwritten.
/// </remarks>
internal sealed partial class TestVerdictService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    ReleaseContentsReader reader,
    IssueFiles files,
    ReleaseCheckViews checkViews,
    TransitionService transitions,
    TrackerAudit audit,
    AfterCommit afterCommit,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<TestVerdictService> logger)
{
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<TestVerdictOutcome>> RecordAsync(
        Guid userId, Guid releaseId, string key, TestVerdictBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, personOnly: true,
            (project, found) => TestVerdictRules.TryRead(body, out var verdict, out var refused)
                ? WriteAsync(
                    userId, project, found.Id, key, verdict, body?.Replaces, body?.RunId, findingId: null, cancellationToken)
                : Task.FromResult<TestVerdictOutcome>(new TestVerdictOutcome.Invalid(refused)),
            cancellationToken);

    public Task<TrackerGate<TestVerdictOutcome>> ClearAsync(
        Guid userId, Guid releaseId, string key, Guid? replaces, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, personOnly: true,
            (project, found) => WriteAsync(
                userId, project, found.Id, key, new RecordedVerdict(TestVerdictResult.CLEARED, null, null), replaces,
                runId: null, findingId: null, cancellationToken),
            cancellationToken);

    /// <summary>
    /// The verdict finishing a run records, with the card move, history and audit of any other. The caller has passed the run's
    /// own gate, holds the release's lock in its transaction and saves; nothing here refuses a token.
    /// </summary>
    /// <returns>The id of the added check, or null when another write got to the issue first.</returns>
    internal async Task<Guid?> RecordByRunAsync(
        Guid userId,
        ProjectEntity project,
        ReleaseRow release,
        string key,
        RecordedVerdict verdict,
        Guid runId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue
            || !await db.HoldMembershipOfAsync(issue, null, cancellationToken)
            || await AddAsync(
                    userId, project, release, issue, verdict, (runId, true), findingId: null, now, cancellationToken)
                is not { } check)
        {
            return null;
        }

        await afterCommit.RunAsync(
            db,
            _ =>
            {
                LogRecorded(verdict.Result, issue.Id, release.Id, project.Id);
                return Task.CompletedTask;
            },
            cancellationToken);
        return check.Id;
    }

    /// <summary>
    /// The verdict a returned finding records, in the caller's transaction. It names the finding's run when that run reports on
    /// the issue, which only a finished one does. The caller has passed the finding's own gate, which is a person's.
    /// </summary>
    internal async Task<TestVerdictOutcome> RecordByFindingAsync(
        Guid userId,
        ProjectEntity project,
        ReleaseRow release,
        IssueRow issue,
        RecordedVerdict verdict,
        Guid? replaces,
        Guid findingId,
        Guid runId,
        CancellationToken cancellationToken) =>
        await WriteAsync(
            userId, project, release.Id, issue.IssueKey, verdict, replaces,
            await ReportsOnAsync(runId, release.Id, issue.Id, cancellationToken) ? runId : null, findingId,
            cancellationToken);

    /// <summary>A release in any state; newest first, clears included.</summary>
    public Task<TrackerGate<TestVerdictOutcome>> ListAsync(
        Guid userId, Guid releaseId, string key, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, personOnly: false,
            (_, release) => HistoryAsync(release, key, cancellationToken), cancellationToken);

    /// <summary>
    /// Reach, then the person, then the key: a CI credential holds no <c>project:contribute</c>, and what it is told is that
    /// only a person records a verdict.
    /// </summary>
    private async Task<TrackerGate<TestVerdictOutcome>> OnReleaseAsync(
        Guid userId,
        Guid releaseId,
        bool personOnly,
        Func<ProjectEntity, ReleaseRow, Task<TestVerdictOutcome>> work,
        CancellationToken cancellationToken)
    {
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken) is not { } found
            || await scope.VisibleAsync(userId, found.ProjectId, cancellationToken) is not { } project)
        {
            return new TrackerGate<TestVerdictOutcome>.Unreachable();
        }

        if (personOnly && token.Token is not null)
        {
            return new TrackerGate<TestVerdictOutcome>.Allowed(new TestVerdictOutcome.PersonRequired());
        }

        return await access.CanDoAsync(userId, project.Id, Contribute, cancellationToken)
            ? new TrackerGate<TestVerdictOutcome>.Allowed(await work(project, found))
            : new TrackerGate<TestVerdictOutcome>.Denied();
    }

    private async Task<TestVerdictOutcome> WriteAsync(
        Guid userId,
        ProjectEntity project,
        Guid releaseId,
        string key,
        RecordedVerdict verdict,
        Guid? replaces,
        Guid? runId,
        Guid? findingId,
        CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleaseCheckSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, project.Id);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, releaseId);
        try
        {
            var outcome = await LockedAsync(
                userId, project, releaseId, key, verdict, replaces, runId, findingId, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>
    /// One transaction, the caller's when one is open: the release, the issue and the current verdict are read under the
    /// release's lock.
    /// </summary>
    private async Task<TestVerdictOutcome> LockedAsync(
        Guid userId,
        ProjectEntity project,
        Guid releaseId,
        string key,
        RecordedVerdict verdict,
        Guid? replaces,
        Guid? runId,
        Guid? findingId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR NO KEY UPDATE", cancellationToken);
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == releaseId, cancellationToken) is not { } release)
        {
            return new TestVerdictOutcome.NotFound();
        }

        if (StateRefusal(release) is { } refused)
        {
            return refused;
        }

        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue || issue.ProjectId != release.ProjectId)
        {
            return new TestVerdictOutcome.NotFound();
        }

        if (!(await db.InReleaseIdsAsync(release, cancellationToken)).Contains(issue.Id))
        {
            return new TestVerdictOutcome.NotAReleaseIssue();
        }

        if (runId is { } named && !await ReportsOnAsync(named, release.Id, issue.Id, cancellationToken))
        {
            return new TestVerdictOutcome.NotTheIssuesRun();
        }

        var current = await db.VerdictsOf(release.Id, issue.Id).FirstOrDefaultAsync(cancellationToken);
        if (!Replaces(verdict.Result, current, replaces))
        {
            return new TestVerdictOutcome.CheckChanged();
        }

        if (!await db.HoldMembershipOfAsync(issue, null, cancellationToken))
        {
            return new TestVerdictOutcome.NotFound();
        }

        (Guid, bool)? source = runId is { } from ? (from, false) : null;
        if (await AddAsync(
                userId, project, release, issue, verdict, source, findingId, time.GetUtcNow(), cancellationToken)
            is not { } check)
        {
            return new TestVerdictOutcome.Stale();
        }

        await db.SaveChangesAsync(cancellationToken);
        await files.ClaimNamedAsync(userId, project.Id, check.Note, AttachmentOwner.ReleaseCheck, check.Id, cancellationToken);
        var view = (await reader.ReadAsync(release, cancellationToken)).Issues.Single(row => row.Key == issue.IssueKey);
        await afterCommit.RunAsync(
            db,
            _ =>
            {
                TrackerTelemetry.ReleaseChecks.Add(
                    1,
                    new KeyValuePair<string, object?>(TrackerTelemetry.KindTag, TrackerTelemetry.VerdictKind),
                    new KeyValuePair<string, object?>(TrackerTelemetry.ResultTag, verdict.Result.ToString().ToLowerInvariant()));
                LogRecorded(verdict.Result, issue.Id, release.Id, project.Id);
                return Task.CompletedTask;
            },
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new TestVerdictOutcome.Recorded(view);
    }

    /// <summary>The status move the verdict calls for, then the check and its history; the caller saves.</summary>
    /// <param name="source">The run the verdict names and whether finishing it recorded it, or null.</param>
    /// <returns>Null when another write got to the issue first, and then nothing was added.</returns>
    private async Task<ReleaseCheckRow?> AddAsync(
        Guid userId,
        ProjectEntity project,
        ReleaseRow release,
        IssueRow issue,
        RecordedVerdict verdict,
        (Guid RunId, bool ByRun)? source,
        Guid? findingId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var (stale, movedAt) = await MoveStatusAsync(userId, project, release, issue, verdict.Result, cancellationToken);
        if (stale)
        {
            return null;
        }

        var check = ReleaseCheckRow.Verdict(ids.NewId(), CompanyId, release.Id, issue.Id, verdict, movedAt, userId, now);
        var changes = Changes(issue, release, verdict.Result);
        if (source is { } run)
        {
            check.NameRun(run.RunId, run.ByRun);
            changes["runId"] = run.RunId;
        }

        if (findingId is { } from)
        {
            check.NameFinding(from);
            changes["findingId"] = from;
        }

        db.Add(check);
        audit.Record(project.Id, userId, "issue.tested", "issue", issue.Id, changes, now);
        audit.Record(project.Id, userId, "release.verdict_recorded", "release", release.Id, (JsonObject)changes.DeepClone(), now);
        return check;
    }

    /// <summary>A run a verdict may name: one of this release that reports on the issue, which only a finished one does.</summary>
    private Task<bool> ReportsOnAsync(Guid runId, Guid releaseId, Guid issueId, CancellationToken cancellationToken) =>
        db.Set<RunbookRunIssueRow>().AnyAsync(
            row => row.RunId == runId
                && row.IssueId == issueId
                && db.Set<RunbookRunRow>().Any(run => run.Id == runId && run.ReleaseId == releaseId),
            cancellationToken);

    private static TestVerdictOutcome? StateRefusal(ReleaseRow release) => Enum.Parse<ReleaseStatus>(release.Status) switch
    {
        ReleaseStatus.OPEN => new TestVerdictOutcome.NotCut(),
        ReleaseStatus.CLOSED => new TestVerdictOutcome.Frozen(
            $"Release {release.Version} is closed, so its verdicts no longer change."),
        _ => null,
    };

    /// <summary>
    /// The caller names the verdict it saw, or none when there was none. A clear also needs one to clear: the current row,
    /// and not one that is itself a clear.
    /// </summary>
    private static bool Replaces(TestVerdictResult result, ReleaseCheckRow? current, Guid? replaces) =>
        current?.Id == replaces
        && (result != TestVerdictResult.CLEARED || current is { Outcome: not TestVerdictResult.CLEARED });

    /// <summary>
    /// The status move the verdict calls for, by the mover under its own rules with the person as the actor. A move the
    /// workflow or review-to-close refuses leaves the status, and the verdict is recorded all the same. The move is decided on
    /// the issue as the membership lock reloaded it.
    /// </summary>
    /// <returns>
    /// Whether another write got to the issue first, and the status time this move gave it: what tells a verdict's move from
    /// a change to the issue, so no result of a linked case is cut off by it.
    /// </returns>
    private async Task<(bool Stale, DateTime? MovedAt)> MoveStatusAsync(
        Guid userId,
        ProjectEntity project,
        ReleaseRow release,
        IssueRow issue,
        TestVerdictResult result,
        CancellationToken cancellationToken)
    {
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var enteredAt = issue.StatusEnteredAt;
        var movedByAFailure = await db.VerdictsOf(release.Id, issue.Id)
            .AnyAsync(
                check => check.MovedAt == enteredAt && check.Result == nameof(TestVerdictResult.FAIL), cancellationToken);
        var role = TestStateRules.MoveOf(result, IssueCatalogue.KindOf(catalogue.Statuses[issue.StatusId]), movedByAFailure);
        if (role is null || catalogue.StatusIn(role.Value) is not { } target)
        {
            return (false, null);
        }

        switch (await transitions.MoveGatedAsync(userId, project, issue, target.Id, cancellationToken))
        {
            case TransitionOutcome.Moved:
                return (false, issue.StatusEnteredAt);
            case TransitionOutcome.Stale:
                return (true, null);
            case var refusal:
                LogNotMoved(issue.Id, release.Id, refusal.GetType().Name);
                return (false, null);
        }
    }

    private static JsonObject Changes(IssueRow issue, ReleaseRow release, TestVerdictResult result) => new()
    {
        ["key"] = issue.IssueKey,
        ["result"] = result.ToString(),
        ["releaseId"] = release.Id,
        ["version"] = release.Version,
    };

    private async Task<TestVerdictOutcome> HistoryAsync(ReleaseRow release, string key, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue || issue.ProjectId != release.ProjectId)
        {
            return new TestVerdictOutcome.NotFound();
        }

        var checks = await db.VerdictsOf(release.Id, issue.Id).ToListAsync(cancellationToken);
        return new TestVerdictOutcome.Listed(await checkViews.VerdictsAsync(issue.IssueKey, checks, cancellationToken));
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Recorded verdict {Result} on issue {IssueId} in release {ReleaseId} of project {ProjectId}")]
    private partial void LogRecorded(TestVerdictResult result, Guid issueId, Guid releaseId, Guid projectId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The verdict on issue {IssueId} in release {ReleaseId} stands and its status stays: the move answered {Refusal}")]
    private partial void LogNotMoved(Guid issueId, Guid releaseId, string refusal);
}
