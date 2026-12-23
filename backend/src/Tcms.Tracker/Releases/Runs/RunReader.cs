using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Releases.Runbooks;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using RunbookRunView = Tcms.Http.Contract.RunbookRun;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;
using RunResultView = Tcms.Http.Contract.RunResult;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>Runbook runs as they are read (plan 045). Ungated: the caller has passed the project gate.</summary>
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

    /// <summary>The run and its results. Its issues, assumptions and deviations are written when it is finished.</summary>
    public async Task<RunbookRunView> ReadAsync(RunbookRunRow run, CancellationToken cancellationToken)
    {
        var results = await db.Set<RunbookRunResultRow>().AsNoTracking()
            .Where(result => result.RunId == run.Id)
            .ToListAsync(cancellationToken);
        var everyone = await StartersAsync([run], cancellationToken);
        var summary = SummaryOf(run, everyone);
        return new RunbookRunView(
            areaId: summary.AreaId,
            assistant: summary.Assistant,
            assumptions: [],
            build: summary.Build,
            deviations: [],
            environment: summary.Environment,
            finishedAt: summary.FinishedAt,
            id: summary.Id,
            issues: [],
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
