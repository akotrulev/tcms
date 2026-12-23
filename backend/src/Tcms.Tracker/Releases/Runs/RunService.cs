using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using RunbookRow = Tcms.Tracker.Persistence.Runbook;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>
/// Runbook runs (plan 045): read and listed with <c>project:contribute</c>, started and reported to by a tester who has it.
/// A release has one <c>RUNNING</c> run per part.
/// </summary>
/// <remarks>
/// A start locks the release row, which a close locks too. A report locks its run's row, which a start and a close update to
/// abandon it, so neither lands on a run another has just ended.
/// </remarks>
internal sealed partial class RunService(
    TcmsDbContext db,
    ProjectScope scope,
    ReleaseAreaService areas,
    RunReader reader,
    RunFiles runFiles,
    IssueFiles files,
    IPeopleDirectory people,
    TrackerAudit audit,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<RunService> logger)
{
    private const string Contribute = "project:contribute";
    private const string RunningIndex = "uq_runbook_run_running";
    private const string NumberIndex = "uq_runbook_run_number";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>A release's close abandons its running runs, in the close's transaction.</summary>
    public static Task<int> AbandonRunningAsync(TcmsDbContext db, Guid releaseId, CancellationToken cancellationToken) =>
        AbandonAsync(db.Set<RunbookRunRow>().Where(run => run.ReleaseId == releaseId), cancellationToken);

    public Task<TrackerGate<RunbookRunOutcome>> ListAsync(
        Guid userId, Guid releaseId, Guid? areaId, int? part, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, testersOnly: false,
            async release =>
            {
                if (part is not { } number || number < 1)
                {
                    return new RunbookRunOutcome.Invalid(FieldErrors.One("part", "Send a part number of 1 or more."));
                }

                var runs = await db.Set<RunbookRunRow>().AsNoTracking()
                    .Where(run => run.ReleaseId == releaseId && run.AreaId == areaId && run.Part == number)
                    .OrderByDescending(run => run.Number)
                    .ToListAsync(cancellationToken);

                // A run proves the part was there, whatever a close has since carried out of the area.
                if (runs.Count == 0 && !await areas.HasPartAsync(release, areaId, number, cancellationToken))
                {
                    return new RunbookRunOutcome.NotFound();
                }

                return new RunbookRunOutcome.Listed(await reader.SummariesAsync(runs, cancellationToken));
            },
            cancellationToken);

    public Task<TrackerGate<RunbookRunOutcome>> ReadAsync(
        Guid userId, Guid releaseId, Guid runId, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, testersOnly: false,
            async _ => await FindAsync(releaseId, runId, cancellationToken) is { } run
                ? new RunbookRunOutcome.Read(await reader.ReadAsync(run, cancellationToken))
                : new RunbookRunOutcome.NotFound(),
            cancellationToken);

    public Task<TrackerGate<RunbookRunOutcome>> StartAsync(
        Guid userId, Guid releaseId, RunStartBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, testersOnly: true,
            release => TracedAsync(
                userId, release.ProjectId,
                () => RunRules.TryReadStart(body, out var content, out var refused)
                    ? RetriedStartAsync(userId, releaseId, content, cancellationToken)
                    : Task.FromResult<RunbookRunOutcome>(new RunbookRunOutcome.Invalid(refused))),
            cancellationToken);

    public Task<TrackerGate<RunbookRunOutcome>> ReportAsync(
        Guid userId, Guid releaseId, Guid runId, Guid testId, RunResultBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, testersOnly: true,
            _ => RunRules.TryReadResult(body, out var content, out var refused)
                ? SaveResultAsync(userId, releaseId, runId, testId, content, cancellationToken)
                : Task.FromResult<RunbookRunOutcome>(new RunbookRunOutcome.Invalid(refused)),
            cancellationToken);

    /// <summary>
    /// The one gate of a run: the release, then the caller's reach, then whether they may test at all, then the permission.
    /// </summary>
    internal async Task<TrackerGate<RunbookRunOutcome>> OnReleaseAsync(
        Guid userId,
        Guid releaseId,
        bool testersOnly,
        Func<ReleaseRow, Task<RunbookRunOutcome>> work,
        CancellationToken cancellationToken)
    {
        if (await ReleaseAsync(releaseId, cancellationToken) is not { } release)
        {
            return new TrackerGate<RunbookRunOutcome>.Unreachable();
        }

        if (testersOnly && !RunRules.IsTester(token.Token))
        {
            return await scope.VisibleAsync(userId, release.ProjectId, cancellationToken) is null
                ? new TrackerGate<RunbookRunOutcome>.Unreachable()
                : new TrackerGate<RunbookRunOutcome>.Allowed(new RunbookRunOutcome.AssistantNotAllowed());
        }

        return await scope.GatedAsync(userId, release.ProjectId, Contribute, _ => work(release), cancellationToken);
    }

    private async Task<RunbookRunOutcome> TracedAsync(
        Guid userId, Guid projectId, Func<Task<RunbookRunOutcome>> work)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleaseRunStartSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await work();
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
    /// The release lock makes starts take turns. Should the indexes still find two, the second is run again: it then reads the
    /// run the first made, and abandons it.
    /// </summary>
    private async Task<RunbookRunOutcome> RetriedStartAsync(
        Guid userId, Guid releaseId, RunStartContent content, CancellationToken cancellationToken)
    {
        try
        {
            return await CreateAsync(userId, releaseId, content, cancellationToken);
        }
        catch (DbUpdateException race) when (
            race.InnerException is PostgresException { ConstraintName: RunningIndex or NumberIndex })
        {
            db.ChangeTracker.Clear();
            return await CreateAsync(userId, releaseId, content, cancellationToken);
        }
    }

    private async Task<RunbookRunOutcome> CreateAsync(
        Guid userId, Guid releaseId, RunStartContent content, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR NO KEY UPDATE", cancellationToken);
        if (await ReleaseAsync(releaseId, cancellationToken) is not { } release)
        {
            return new RunbookRunOutcome.NotFound();
        }

        if (RunRules.StateRefusal(Enum.Parse<ReleaseStatus>(release.Status), release.Version) is { } refused)
        {
            return refused;
        }

        switch (await areas.TakeAsync(userId, release, content.AreaId, content.Part, cancellationToken))
        {
            case AreaTake.Unknown:
                return new RunbookRunOutcome.NotFound();
            case AreaTake.Owned owned:
                return new RunbookRunOutcome.AreaOwned(await OwnedDetailAsync(owned.OwnerId, cancellationToken));
        }

        var earlier = db.Set<RunbookRunRow>()
            .Where(run => run.ReleaseId == releaseId && run.AreaId == content.AreaId && run.Part == content.Part);
        var number = (await earlier.MaxAsync(run => (int?)run.Number, cancellationToken) ?? 0) + 1;

        // Before the insert: the part's one running run is a unique index.
        var abandoned = await AbandonAsync(earlier, cancellationToken);
        var now = time.GetUtcNow();
        var created = RunbookRunRow.Start(
            ids.NewId(), CompanyId, release.ProjectId, release.Id, content.AreaId, (short)content.Part, number, userId,
            content.Assistant, content.Build, content.Environment, now);
        db.Add(created);
        audit.Record(
            release.ProjectId, userId, "release.run_started", "release", release.Id,
            new JsonObject
            {
                ["runId"] = created.Id,
                ["areaId"] = content.AreaId,
                ["part"] = content.Part,
                ["number"] = number,
            },
            now);
        await db.SaveChangesAsync(cancellationToken);
        var view = await reader.ReadAsync(created, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogStarted(created.Id, release.Id, release.ProjectId, number, abandoned);
        return new RunbookRunOutcome.Started(view);
    }

    private async Task<RunbookRunOutcome> SaveResultAsync(
        Guid userId,
        Guid releaseId,
        Guid runId,
        Guid testId,
        RunResultContent content,
        CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM runbook_run WHERE id = {runId} AND release_id = {releaseId} FOR NO KEY UPDATE",
            cancellationToken);
        if (await FindAsync(releaseId, runId, cancellationToken) is not { } run
            || await ReleaseAsync(releaseId, cancellationToken) is not { } release)
        {
            return new RunbookRunOutcome.NotFound();
        }

        if (RunRules.ReportRefusal(
                run.StartedBy == userId,
                Enum.Parse<ReleaseStatus>(release.Status),
                release.Version,
                Enum.Parse<RunbookRunStatus>(run.Status)) is { } refused)
        {
            return refused;
        }

        var test = await db.Set<RunbookTestRow>().AsNoTracking()
            .Where(row => row.Id == testId
                && db.Set<RunbookRow>().Any(runbook =>
                    runbook.Id == row.RunbookId && runbook.ProjectId == run.ProjectId && runbook.AreaId == run.AreaId))
            .SingleOrDefaultAsync(cancellationToken);
        if (test is null || !RunRules.RunsFor(test.RetiredAt, test.StackId, release.StackId))
        {
            return new RunbookRunOutcome.NotARunbookTest();
        }

        var result = await db.Set<RunbookRunResultRow>()
            .SingleOrDefaultAsync(row => row.RunId == run.Id && row.TestId == test.Id, cancellationToken);
        if (result is null)
        {
            result = RunbookRunResultRow.Of(ids.NewId(), CompanyId, run.Id, test.Id);
            db.Add(result);
        }

        result.Report(test.RevisionId, content.Outcome, content.Checked, content.Observed, time.GetUtcNow());
        if (content.DraftIds.Count > 0)
        {
            var held = await runFiles.OfResultsAsync([result.Id], cancellationToken);
            if (held.Count + content.DraftIds.Count > RunRules.MaxFiles)
            {
                return new RunbookRunOutcome.Invalid(
                    FieldErrors.One("draftIds", $"A result holds at most {RunRules.MaxFiles} files."));
            }

            var claimed = await files.ClaimAsync(
                userId, run.ProjectId, content.DraftIds, AttachmentOwner.RunResult, result.Id, cancellationToken);
            if (claimed != content.DraftIds.Count)
            {
                // Disposing the transaction takes back the ones that did claim.
                return new RunbookRunOutcome.NotYourDraft();
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        var view = (await reader.ResultsAsync(run, [result], cancellationToken))[0];
        await transaction.CommitAsync(cancellationToken);
        LogReported(run.Id, test.Id, result.Outcome);
        return new RunbookRunOutcome.Reported(view);
    }

    private async Task<string> OwnedDetailAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var owner = (await people.ResolveAsync(CompanyId, new HashSet<Guid> { ownerId }, cancellationToken))
            .GetValueOrDefault(ownerId);
        return $"{owner?.DisplayName ?? "Somebody else"} owns this part of the release. Ask them to hand it over.";
    }

    private Task<ReleaseRow?> ReleaseAsync(Guid releaseId, CancellationToken cancellationToken) =>
        db.Set<ReleaseRow>().AsNoTracking().SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken);

    private Task<RunbookRunRow?> FindAsync(Guid releaseId, Guid runId, CancellationToken cancellationToken) =>
        db.Set<RunbookRunRow>().AsNoTracking()
            .SingleOrDefaultAsync(run => run.Id == runId && run.ReleaseId == releaseId, cancellationToken);

    private static Task<int> AbandonAsync(IQueryable<RunbookRunRow> runs, CancellationToken cancellationToken) =>
        runs.Where(run => run.Status == nameof(RunbookRunStatus.RUNNING))
            .ExecuteUpdateAsync(
                set => set.SetProperty(run => run.Status, nameof(RunbookRunStatus.ABANDONED)), cancellationToken);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Started run {RunId} of release {ReleaseId} of project {ProjectId}: number {Number}, {Abandoned} abandoned")]
    private partial void LogStarted(Guid runId, Guid releaseId, Guid projectId, int number, int abandoned);

    [LoggerMessage(Level = LogLevel.Information, Message = "Run {RunId} reported test {TestId}: {Outcome}")]
    private partial void LogReported(Guid runId, Guid testId, string outcome);
}
