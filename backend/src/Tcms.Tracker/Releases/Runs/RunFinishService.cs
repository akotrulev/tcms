using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Sorting;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;
using RunbookRunAssumptionRow = Tcms.Tracker.Persistence.RunbookRunAssumption;
using RunbookRunIssueRow = Tcms.Tracker.Persistence.RunbookRunIssue;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>
/// Finishing a runbook run, which decides each issue's outcome and records or holds it, and a person's confirmation of what the
/// run assumed (plan 045).
/// </summary>
/// <remarks>
/// A finish is one transaction. It locks the release row and then the run's: a close holds the release and then updates its
/// runs, so the other order would deadlock, and a report locks the run's row alone.
/// </remarks>
internal sealed partial class RunFinishService(
    TcmsDbContext db,
    RunService runs,
    TestVerdictService verdicts,
    RunReader reader,
    IProjectClassification classification,
    IProjectAccess access,
    ProjectScope scope,
    TrackerAudit audit,
    AfterCommit afterCommit,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<RunFinishService> logger)
{
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<RunbookRunOutcome>> FinishAsync(
        Guid userId, Guid releaseId, Guid runId, RunFinishBody? body, CancellationToken cancellationToken) =>
        runs.OnReleaseAsync(
            userId, releaseId, testersOnly: true,
            release => RunRules.TryReadFinish(body, out var content, out var refused)
                ? TracedAsync(userId, release, runId, content, cancellationToken)
                : Task.FromResult<RunbookRunOutcome>(new RunbookRunOutcome.Invalid(refused)),
            cancellationToken);

    /// <summary>Reach, then the person, then the permission, as a verdict's writes are judged.</summary>
    public async Task<TrackerGate<RunbookRunOutcome>> ConfirmAsync(
        Guid userId,
        Guid releaseId,
        Guid runId,
        Guid assumptionId,
        RunAssumptionBody? body,
        CancellationToken cancellationToken)
    {
        if (await ReleaseAsync(releaseId, cancellationToken) is not { } release
            || await scope.VisibleAsync(userId, release.ProjectId, cancellationToken) is null)
        {
            return new TrackerGate<RunbookRunOutcome>.Unreachable();
        }

        if (token.Token is not null)
        {
            return new TrackerGate<RunbookRunOutcome>.Allowed(new RunbookRunOutcome.PersonRequired());
        }

        if (!await access.CanDoAsync(userId, release.ProjectId, Contribute, cancellationToken))
        {
            return new TrackerGate<RunbookRunOutcome>.Denied();
        }

        return new TrackerGate<RunbookRunOutcome>.Allowed(
            RunRules.TryReadCorrection(body, out var correction, out var refused)
                ? await ApplyConfirmationAsync(userId, releaseId, runId, assumptionId, correction, cancellationToken)
                : new RunbookRunOutcome.Invalid(refused));
    }

    private async Task<RunbookRunOutcome> ApplyConfirmationAsync(
        Guid userId,
        Guid releaseId,
        Guid runId,
        Guid assumptionId,
        string? correction,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockReleaseAsync(releaseId, cancellationToken);
        if (await ReleaseAsync(releaseId, cancellationToken) is not { } release)
        {
            return new RunbookRunOutcome.NotFound();
        }

        if (RunRules.StateRefusal(Enum.Parse<ReleaseStatus>(release.Status), release.Version) is { } refused)
        {
            return refused;
        }

        if (await db.Set<RunbookRunAssumptionRow>().SingleOrDefaultAsync(
                row => row.Id == assumptionId
                    && row.RunId == runId
                    && db.Set<RunbookRunRow>().Any(run => run.Id == runId && run.ReleaseId == releaseId),
                cancellationToken) is not { } assumption)
        {
            return new RunbookRunOutcome.NotFound();
        }

        var now = time.GetUtcNow();
        assumption.Confirm(userId, correction, now);
        audit.Record(
            release.ProjectId, userId, "release.run_assumption_confirmed", "release", release.Id,
            new JsonObject
            {
                ["runId"] = runId,
                ["assumptionId"] = assumptionId,
                ["corrected"] = correction is not null,
            },
            now);
        await db.SaveChangesAsync(cancellationToken);
        var view = (await reader.AssumptionsAsync([assumption], cancellationToken))[0];
        await transaction.CommitAsync(cancellationToken);
        LogConfirmed(assumptionId, runId, release.ProjectId, correction is not null);
        return new RunbookRunOutcome.Confirmed(view);
    }

    private async Task<RunbookRunOutcome> TracedAsync(
        Guid userId, ReleaseRow release, Guid runId, RunFinishContent content, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleaseRunFinishSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, release.ProjectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, release.Id);
        try
        {
            var outcome = await LockedAsync(userId, release.Id, runId, content, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<RunbookRunOutcome> LockedAsync(
        Guid userId, Guid releaseId, Guid runId, RunFinishContent content, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockReleaseAsync(releaseId, cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM runbook_run WHERE id = {runId} AND release_id = {releaseId} FOR NO KEY UPDATE",
            cancellationToken);
        if (await db.Set<RunbookRunRow>().SingleOrDefaultAsync(
                row => row.Id == runId && row.ReleaseId == releaseId, cancellationToken) is not { } run
            || await ReleaseAsync(releaseId, cancellationToken) is not { } release
            || await db.Set<ProjectEntity>().AsNoTracking().SingleOrDefaultAsync(
                row => row.Id == run.ProjectId, cancellationToken) is not { } project)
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

        var part = await PartAsync(release, run, cancellationToken);
        var sheets = await SheetsAsync(release.Id, part, cancellationToken);
        if (NamedRefusal(part, sheets, content) is { } named)
        {
            return named;
        }

        var now = time.GetUtcNow();
        var decided = await DecideAsync(release, run, part, sheets, content, cancellationToken);
        var rows = new List<RunbookRunIssueRow>(decided.Count);
        foreach (var issue in decided)
        {
            Guid? checkId = null;
            if (issue.Recording.Records)
            {
                var verdict = new RecordedVerdict(
                    Enum.Parse<TestVerdictResult>(issue.Outcome.Result.ToString()),
                    issue.Outcome.Checked,
                    RunOutcomeRules.VerdictNoteOf(issue.Outcome));
                checkId = await verdicts.RecordByRunAsync(
                    userId, project, release, issue.Key, verdict, run.Id, now, cancellationToken);
                if (checkId is null)
                {
                    return new RunbookRunOutcome.Stale();
                }
            }

            rows.Add(RunbookRunIssueRow.Of(
                ids.NewId(), CompanyId, run.Id, issue.Id, issue.Outcome, issue.Recording.Waiting, checkId));
        }

        db.AddRange(rows);
        db.AddRange(content.Assumptions.Select(assumption => RunbookRunAssumptionRow.Of(
            ids.NewId(), CompanyId, run.Id,
            assumption.IssueKey is { } key ? part.IdOf(key) : null, assumption)));
        run.Finish(RunColumns.ToJson(content.Deviations), content.LeftBehind, now);
        var recorded = decided.Count(issue => issue.Recording.Records);
        var waiting = decided.Count(issue => issue.Recording.Waiting is not null);
        audit.Record(
            run.ProjectId, userId, "release.run_finished", "release", release.Id,
            new JsonObject
            {
                ["runId"] = run.Id,
                ["areaId"] = run.AreaId,
                ["part"] = (int)run.Part,
                ["number"] = run.Number,
                ["recorded"] = recorded,
                ["waiting"] = waiting,
            },
            now);
        await db.SaveChangesAsync(cancellationToken);
        var view = await reader.ReadAsync(run, cancellationToken);
        await afterCommit.RunAsync(
            db,
            _ =>
            {
                foreach (var issue in decided)
                {
                    Count(issue.Recording, issue.Outcome.Result);
                }

                LogFinished(run.Id, release.Id, run.ProjectId, decided.Count, recorded, waiting);
                return Task.CompletedTask;
            },
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new RunbookRunOutcome.Finished(view);
    }

    /// <summary>The issues the run's part counts, as the release page splits them.</summary>
    private async Task<RunPart> PartAsync(ReleaseRow release, RunbookRunRow run, CancellationToken cancellationToken)
    {
        var held = await ReleaseIssues.ReadAsync(db, release, cancellationToken);
        var lists = SortingLists.Of(await classification.VocabularyAsync(release.ProjectId, cancellationToken));
        var parts = await db.Set<ReleaseAreaRow>().AsNoTracking()
            .Where(row => row.ReleaseId == release.Id && row.AreaId == run.AreaId)
            .Select(row => (int)row.Part)
            .ToListAsync(cancellationToken);
        var issues = held.Listed
            .Where(issue => lists.LiveArea(issue.AreaId) == run.AreaId
                && CutRules.PartOf(issue.ReleasePart, issue.ReleasePartAreaId, run.AreaId, parts) == run.Part)
            .ToList();
        return new RunPart(held, issues);
    }

    /// <summary>The sheet entries of the part's issues, by issue.</summary>
    private async Task<IReadOnlyDictionary<Guid, SheetFacts>> SheetsAsync(
        Guid releaseId, RunPart part, CancellationToken cancellationToken)
    {
        var issueIds = part.Issues.Select(issue => issue.Id).ToList();
        return (await db.Set<ReleasePackEntryRow>().AsNoTracking()
                .Where(entry => entry.ReleaseId == releaseId && issueIds.Contains(entry.IssueId))
                .ToListAsync(cancellationToken))
            .ToDictionary(
                entry => entry.IssueId,
                entry => new SheetFacts(CheckLines.Read(entry.Body), entry.EvidenceOnly, entry.NoScreen));
    }

    /// <summary>Every issue named is counted in the part, and only evidence gives an outcome by hand.</summary>
    private static RunbookRunOutcome? NamedRefusal(
        RunPart part, IReadOnlyDictionary<Guid, SheetFacts> sheets, RunFinishContent content)
    {
        var named = content.Issues.Select(issue => issue.Key)
            .Concat(content.Assumptions.Select(assumption => assumption.IssueKey).OfType<string>());
        if (named.Any(key => part.IdOf(key) is null))
        {
            return new RunbookRunOutcome.NotAReleaseIssue();
        }

        var errors = new FieldErrors();
        foreach (var ((key, issue), index) in content.Issues.Select((issue, index) => (issue, index)))
        {
            var byEvidence = sheets.GetValueOrDefault(part.IdOf(key)!.Value) is { EvidenceOnly: true };
            if (RunOutcomeRules.Refusal(issue, byEvidence) is { } fault)
            {
                errors.Add($"issues[{index}].{fault.Member}", fault.Message);
            }
        }

        return errors.IsEmpty ? null : new RunbookRunOutcome.Invalid(errors.ToDictionary());
    }

    private async Task<IReadOnlyList<Decided>> DecideAsync(
        ReleaseRow release,
        RunbookRunRow run,
        RunPart part,
        IReadOnlyDictionary<Guid, SheetFacts> sheets,
        RunFinishContent content,
        CancellationToken cancellationToken)
    {
        var issueIds = part.Issues.Select(issue => issue.Id).ToList();
        var carrying = await CarryingAsync(run.Id, part, cancellationToken);
        var catalogue = await IssueCatalogue.LoadAsync(db, [release.ProjectId], cancellationToken);
        var current = await db.CurrentVerdictsAsync(release.Id, cancellationToken);
        var tested = part.Held.ForTesting(current, catalogue).ToDictionary(issue => issue.Id);
        var earlier = await db.ReportedRunsAsync(release.Id, issueIds, cancellationToken);
        var answeredAt = await db.AnsweredAtAsync(release.Id, issueIds, cancellationToken);
        var named = content.Issues.ToDictionary(issue => issue.Key, issue => issue.Value, StringComparer.Ordinal);

        return part.Issues
            .Where(issue => carrying.Contains(issue.Id) || named.ContainsKey(issue.IssueKey))
            .Select(issue =>
            {
                var sheet = sheets.GetValueOrDefault(issue.Id);
                var results = carrying[issue.Id].ToList();
                var outcome = RunOutcomeRules.Of(sheet, results, named.GetValueOrDefault(issue.IssueKey));
                var latest = current.GetValueOrDefault(issue.Id);
                var recording = RunRecordingRules.Of(new RecordingFacts(
                    outcome.Result,
                    outcome.Checked,
                    tested[issue.Id].State,
                    latest is null ? null : new StandingVerdict(latest.Outcome, latest.ByRun, latest.Surface),
                    tested[issue.Id].MustTest,
                    RunOutcomeRules.HasScreen(sheet, results),
                    RunRecordingRules.EarlierFailureWaits(
                        earlier[issue.Id], answeredAt.TryGetValue(issue.Id, out var at) ? at : null)));
                return new Decided(issue.Id, issue.IssueKey, outcome, recording);
            })
            .ToList();
    }

    /// <summary>
    /// The run's results by the counted issue their test carries, in test order. The carries are those of the text that ran.
    /// </summary>
    private async Task<ILookup<Guid, CarryingResult>> CarryingAsync(
        Guid runId, RunPart part, CancellationToken cancellationToken)
    {
        var reported = await db.Set<RunbookRunResultRow>().AsNoTracking()
            .Where(result => result.RunId == runId)
            .Join(db.Set<RunbookTestRow>(), result => result.TestId, test => test.Id, (result, test) => new { result, test })
            .Join(
                db.Set<RunbookRevisionRow>(), row => row.result.RevisionId, revision => revision.Id,
                (row, revision) => new { row.result, row.test, revision.Carries })
            .OrderBy(row => row.test.Number)
            .ToListAsync(cancellationToken);
        var counted = part.CountedByCarried();
        return reported
            .SelectMany(row => RevisionColumns.Carries(row.Carries)
                .Where(carry => counted.ContainsKey(carry.IssueId))
                .GroupBy(carry => counted[carry.IssueId])
                .Select(carries => (
                    IssueId: carries.Key,
                    Result: new CarryingResult(
                        row.test.Key,
                        Enum.Parse<RunResultOutcome>(row.result.Outcome),
                        row.result.Checked is null ? null : Enum.Parse<RunSurface>(row.result.Checked),
                        carries.Select(carry => carry.CheckId).OfType<string>().ToHashSet(StringComparer.Ordinal)))))
            .ToLookup(carried => carried.IssueId, carried => carried.Result);
    }

    /// <summary>One issue of one finished run on the outcomes counter.</summary>
    internal static void Count(Recording recording, RunIssueResult result)
    {
        var disposition = recording switch
        {
            { Records: true } => TrackerTelemetry.RecordedDisposition,
            { Waiting: not null } => TrackerTelemetry.WaitingDisposition,
            _ => TrackerTelemetry.UnchangedDisposition,
        };
        TrackerTelemetry.RunOutcomes.Add(
            1,
            new KeyValuePair<string, object?>(TrackerTelemetry.DispositionTag, disposition),
            new KeyValuePair<string, object?>(TrackerTelemetry.ResultTag, result.ToString().ToLowerInvariant()));
    }

    private Task LockReleaseAsync(Guid releaseId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR NO KEY UPDATE", cancellationToken);

    private Task<ReleaseRow?> ReleaseAsync(Guid releaseId, CancellationToken cancellationToken) =>
        db.Set<ReleaseRow>().AsNoTracking().SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Finished run {RunId} of release {ReleaseId} of project {ProjectId}: "
            + "{Issues} issues, {Recorded} recorded, {Waiting} waiting")]
    private partial void LogFinished(Guid runId, Guid releaseId, Guid projectId, int issues, int recorded, int waiting);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Confirmed assumption {AssumptionId} of run {RunId} of project {ProjectId}, corrected: {Corrected}")]
    private partial void LogConfirmed(Guid assumptionId, Guid runId, Guid projectId, bool corrected);

    /// <summary>A run's part: the release's issues and the ones of them the part counts, by number.</summary>
    private sealed record RunPart(ReleaseIssues Held, IReadOnlyList<IssueRow> Issues)
    {
        public Guid? IdOf(string key) => Issues.FirstOrDefault(issue => issue.IssueKey == key)?.Id;

        /// <summary>Each issue a test may carry, mapped to the counted one it counts for: itself, or its story.</summary>
        public IReadOnlyDictionary<Guid, Guid> CountedByCarried() =>
            Issues
                .SelectMany(issue => Held.Tasks[issue.Id].Select(task => (Carried: task.Id, Counted: issue.Id))
                    .Prepend((Carried: issue.Id, Counted: issue.Id)))
                .ToDictionary(pair => pair.Carried, pair => pair.Counted);
    }

    private sealed record Decided(Guid Id, string Key, IssueOutcome Outcome, Recording Recording);
}
