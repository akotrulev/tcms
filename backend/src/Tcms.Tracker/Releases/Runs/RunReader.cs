using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Releases.Findings;
using Tcms.Tracker.Releases.Runbooks;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using RunAssumptionView = Tcms.Http.Contract.RunAssumption;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;
using RunbookRunAssumptionRow = Tcms.Tracker.Persistence.RunbookRunAssumption;
using RunbookRunIssueRow = Tcms.Tracker.Persistence.RunbookRunIssue;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using RunbookRunView = Tcms.Http.Contract.RunbookRun;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;
using RunResultView = Tcms.Http.Contract.RunResult;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>Runbook runs as they are read (plan 045), with what each found (plan 046). Ungated: the caller has passed the project gate.</summary>
internal sealed class RunReader(
    TcmsDbContext db,
    RunbookReader runbooks,
    RunFiles runFiles,
    IssueFiles files,
    IPeopleDirectory people,
    ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>In the order given.</summary>
    public async Task<IReadOnlyList<RunSummary>> SummariesAsync(
        IReadOnlyList<RunbookRunRow> runs, CancellationToken cancellationToken)
    {
        var everyone = await StartersAsync(runs, cancellationToken);
        return runs.Select(run => SummaryOf(run, everyone)).ToList();
    }

    /// <summary>The run and its results; a finished one with what it decided for each issue and what it assumed.</summary>
    public async Task<RunbookRunView> ReadAsync(RunbookRunRow run, CancellationToken cancellationToken)
    {
        var results = await db.Set<RunbookRunResultRow>().AsNoTracking()
            .Where(result => result.RunId == run.Id)
            .ToListAsync(cancellationToken);
        var everyone = await StartersAsync([run], cancellationToken);
        var summary = SummaryOf(run, everyone);
        var assumed = await db.Set<RunbookRunAssumptionRow>().AsNoTracking()
            .Where(assumption => assumption.RunId == run.Id)
            .OrderBy(assumption => assumption.Id)
            .ToListAsync(cancellationToken);
        return new RunbookRunView(
            areaId: summary.AreaId,
            assistant: summary.Assistant,
            assumptions: await AssumptionsAsync(assumed, cancellationToken),
            build: summary.Build,
            deviations: RunColumns.Deviations(run.Deviations),
            environment: summary.Environment,
            findings: (await db.FindingMarksAsync(finding => finding.RunId == run.Id, cancellationToken))
                .Select(finding => finding.Mark)
                .ToList(),
            finishedAt: summary.FinishedAt,
            id: summary.Id,
            issues: await IssuesAsync(run, cancellationToken),
            leftBehind: run.LeftBehind,
            number: summary.Number,
            part: summary.Part,
            releaseId: run.ReleaseId,
            results: await ResultsAsync(run, results, cancellationToken),
            startedAt: summary.StartedAt,
            startedBy: summary.StartedBy,
            status: summary.Status);
    }

    /// <summary>The results as the wire has them, by test number, each as the revision that ran says it.</summary>
    public async Task<IReadOnlyList<RunResultView>> ResultsAsync(
        RunbookRunRow run, IReadOnlyList<RunbookRunResultRow> results, CancellationToken cancellationToken)
    {
        if (results.Count == 0)
        {
            return [];
        }

        var testIds = results.Select(result => result.TestId).ToList();
        var tests = await db.Set<RunbookTestRow>().AsNoTracking()
            .Where(test => testIds.Contains(test.Id))
            .ToDictionaryAsync(test => test.Id, cancellationToken);
        var revisionIds = results.Select(result => result.RevisionId).ToList();
        var texts = await db.Set<RunbookRevisionRow>().AsNoTracking()
            .Where(revision => revisionIds.Contains(revision.Id))
            .ToDictionaryAsync(revision => revision.Id, cancellationToken);
        var keys = await runbooks.IssueKeysAsync(texts.Values, cancellationToken);
        var rows = await runFiles.OfResultsAsync(results.Select(result => result.Id).ToList(), cancellationToken);
        var views = (await files.ViewsAsync(
                rows, file => RunFiles.Url(run.ReleaseId, run.Id, file.Id), cancellationToken))
            .ToDictionary(view => view.Id);
        var byResult = rows.ToLookup(file => file.OwnerId, file => views[file.Id]);
        return results
            .OrderBy(result => tests[result.TestId].Number)
            .Select(result => ResultOf(
                result, tests[result.TestId], texts[result.RevisionId], keys, byResult[result.Id].ToList()))
            .ToList();
    }

    /// <summary>The verdicts, each that names a run with what that run saw of the issue (<c>runEvidence</c>).</summary>
    /// <param name="issueIds">The issue the verdicts are of, and the tasks under it: a run of a task's test counts for it.</param>
    public async Task<IReadOnlyList<TestVerdict>> WithEvidenceAsync(
        IReadOnlyCollection<Guid> issueIds, IReadOnlyList<TestVerdict> verdicts, CancellationToken cancellationToken)
    {
        var runIds = verdicts.Select(verdict => verdict.RunId).OfType<Guid>().Distinct().ToList();
        if (runIds.Count == 0)
        {
            return verdicts;
        }

        var runs = await db.Set<RunbookRunRow>().AsNoTracking()
            .Where(run => runIds.Contains(run.Id))
            .ToListAsync(cancellationToken);
        var results = await db.Set<RunbookRunResultRow>().AsNoTracking()
            .Where(result => runIds.Contains(result.RunId))
            .ToListAsync(cancellationToken);
        var revisionIds = results.Select(result => result.RevisionId).ToList();
        var texts = await db.Set<RunbookRevisionRow>().AsNoTracking()
            .Where(revision => revisionIds.Contains(revision.Id))
            .ToDictionaryAsync(revision => revision.Id, cancellationToken);
        var carrying = results
            .Where(result => CarriesAny(texts[result.RevisionId], issueIds))
            .ToLookup(result => result.RunId);
        var evidence = new Dictionary<Guid, RunEvidence>();
        foreach (var run in runs)
        {
            evidence[run.Id] = new RunEvidence(
                run.Number, await ResultsAsync(run, [.. carrying[run.Id]], cancellationToken), run.Id);
        }

        return verdicts
            .Select(verdict => verdict.RunId is { } run ? verdict with { RunEvidence = evidence[run] } : verdict)
            .ToList();
    }

    /// <summary>Whether the text of a test, as it ran, carries one of the issues.</summary>
    internal static bool CarriesAny(RunbookRevisionRow text, IReadOnlyCollection<Guid> issueIds) =>
        RevisionColumns.Carries(text.Carries).Any(carry => issueIds.Contains(carry.IssueId));

    /// <summary>In the order given.</summary>
    public async Task<IReadOnlyList<RunAssumptionView>> AssumptionsAsync(
        IReadOnlyList<RunbookRunAssumptionRow> assumptions, CancellationToken cancellationToken)
    {
        var issueIds = assumptions.Select(assumption => assumption.IssueId).OfType<Guid>().Distinct().ToList();
        var keys = await db.Set<IssueRow>().AsNoTracking()
            .Where(issue => issueIds.Contains(issue.Id))
            .ToDictionaryAsync(issue => issue.Id, issue => issue.IssueKey, cancellationToken);
        var everyone = await people.ResolveAsync(
            CompanyId,
            assumptions.Select(assumption => assumption.ConfirmedBy).OfType<Guid>().ToHashSet(),
            cancellationToken);
        return assumptions
            .Select(assumption => new RunAssumptionView(
                answer: assumption.Answer,
                assumed: assumption.Assumed,
                confirmedAt: Instant.Of(assumption.ConfirmedAt),
                confirmedBy: assumption.ConfirmedBy is { } by ? everyone[by] : null,
                correction: assumption.Correction,
                id: assumption.Id,
                issueKey: assumption.IssueId is { } issue ? keys.GetValueOrDefault(issue) : null,
                question: assumption.Question))
            .ToList();
    }

    /// <summary>What the run decided, by issue number; whether a held one still waits is worked out now.</summary>
    private async Task<IReadOnlyList<RunIssue>> IssuesAsync(RunbookRunRow run, CancellationToken cancellationToken)
    {
        var rows = await db.Set<RunbookRunIssueRow>().AsNoTracking()
            .Where(row => row.RunId == run.Id)
            .Join(
                db.Set<IssueRow>(), row => row.IssueId, issue => issue.Id,
                (row, issue) => new { Row = row, issue.IssueKey, issue.KeySeq, issue.Title })
            .OrderBy(found => found.KeySeq)
            .ToListAsync(cancellationToken);
        var issueIds = rows.Select(found => found.Row.IssueId).ToList();
        var reported = await db.ReportedRunsAsync(run.ReleaseId, issueIds, cancellationToken);
        var answeredAt = await db.AnsweredAtAsync(run.ReleaseId, issueIds, cancellationToken);
        return rows
            .Select(found =>
            {
                var row = found.Row;
                var result = Enum.Parse<RunIssueResult>(row.Result);
                RunWaitingReason? waiting = row.Waiting is null ? null : Enum.Parse<RunWaitingReason>(row.Waiting);
                return new RunIssue(
                    @checked: row.Checked is null ? null : Enum.Parse<CheckedSurface>(row.Checked),
                    key: found.IssueKey,
                    note: row.Note,
                    notRun: RunColumns.NotRun(row.NotRun),
                    recorded: row.CheckId is not null,
                    resolved: RunRecordingRules.IsResolved(
                        new ReportedRun(run.FinishedAt.GetValueOrDefault(), result, waiting),
                        reported[row.IssueId],
                        answeredAt.TryGetValue(row.IssueId, out var at) ? at : null),
                    result: result,
                    title: found.Title,
                    waiting: waiting);
            })
            .ToList();
    }

    internal static RunSummary SummaryOf(RunbookRunRow run, IReadOnlyDictionary<Guid, UserRef> everyone) =>
        new(
            areaId: run.AreaId,
            assistant: run.Assistant,
            build: run.Build,
            environment: run.Environment,
            finishedAt: Instant.Of(run.FinishedAt),
            id: run.Id,
            number: run.Number,
            part: run.Part,
            startedAt: Instant.Of(run.StartedAt),
            startedBy: everyone[run.StartedBy],
            status: Enum.Parse<RunbookRunStatus>(run.Status));

    internal static RunResultView ResultOf(
        RunbookRunResultRow result,
        RunbookTestRow test,
        RunbookRevisionRow text,
        IReadOnlyDictionary<Guid, string> issueKeys,
        IReadOnlyList<Http.Contract.Attachment> attachments) =>
        new(
            attachments: attachments,
            carries: RunbookReader.CarriesOf(text, issueKeys),
            @checked: result.Checked is null ? null : Enum.Parse<RunSurface>(result.Checked),
            key: test.Key,
            observed: result.Observed,
            outcome: Enum.Parse<RunResultOutcome>(result.Outcome),
            recordedAt: Instant.Of(result.RecordedAt),
            revisionId: result.RevisionId,
            testId: result.TestId,
            title: text.Title!);

    private Task<IReadOnlyDictionary<Guid, UserRef>> StartersAsync(
        IReadOnlyCollection<RunbookRunRow> runs, CancellationToken cancellationToken) =>
        people.ResolveAsync(CompanyId, runs.Select(run => run.StartedBy).ToHashSet(), cancellationToken);
}
