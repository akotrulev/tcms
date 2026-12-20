using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Statistics;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.History;

/// <summary>
/// One suite's pass rate, run by run — the Java <c>SuiteHistoryService</c>: the rollup rows, and live tallies for the runs the
/// rollup has not reached. Every entry names the suite version it ran under, and the marks come with it, so a change of membership
/// is not read as a regression.
/// </summary>
internal sealed class SuiteHistoryService(
    TcmsDbContext db,
    ProjectScope scope,
    ICaseFacts cases,
    ResultStatuses statuses,
    ExecutionPeople people,
    ConfigurationService configurations,
    RollupFacts rollups,
    ICompanyContext companyContext) : ISuiteHistory
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>A suite with no cases has a history of nothing, which is not a 404.</summary>
    public async Task<SuiteHistoryResponse?> HistoryAsync(
        Guid userId, Guid projectId, Guid suiteId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || (await cases.LiveSuiteIdsAsync(projectId, [suiteId], cancellationToken)).Count == 0)
        {
            return null;
        }

        var marks = await cases.SuiteVersionMarkersAsync(suiteId, cancellationToken);
        var summaries = await rollups.SuiteRunSummariesAsync(suiteId, cancellationToken);
        return new SuiteHistoryResponse(
            SuiteTallies.ComputedAt(summaries),
            await EntriesAsync(projectId, suiteId, marks, summaries, cancellationToken),
            await VersionMarkerViews.OfAsync(people, CompanyId, marks, cancellationToken));
    }

    private async Task<IReadOnlyList<SuiteRunSummary>> EntriesAsync(
        Guid projectId,
        Guid suiteId,
        IReadOnlyList<VersionMark> marks,
        IReadOnlyList<SuiteRunRow> summaries,
        CancellationToken cancellationToken)
    {
        var caseIds = await cases.CaseIdsInSuiteAsync(projectId, suiteId, cancellationToken);
        if (caseIds.Count == 0)
        {
            return [];
        }

        var byRun = summaries.ToDictionary(row => row.RunId, SuiteTallies.Of);
        var tail = await rollups.RunsWithoutSummaryAsync(caseIds, suiteId, cancellationToken);
        if (tail.Count > 0)
        {
            foreach (var (runId, tally) in await LiveTalliesAsync(projectId, caseIds, tail, cancellationToken))
            {
                byRun[runId] = tally;
            }
        }

        var names = (await configurations.OfAsync(projectId, cancellationToken)).ToDictionary(found => found.Id, found => found.Name);
        Guid[] runIds = [.. byRun.Keys];
        var runs = await db.Set<TestRunRow>().AsNoTracking()
            .Where(run => runIds.Contains(run.Id))
            .ToListAsync(cancellationToken);

        // Oldest first, the key breaking ties, so two loads agree on which run came first.
        return
        [
            .. runs.Select(run => Entry(run, byRun[run.Id], marks, names))
                .OrderBy(entry => entry.ExecutedAt)
                .ThenBy(entry => entry.RunKey, StringComparer.Ordinal),
        ];
    }

    /// <summary>The counts of the runs with no rollup row: what happened since the last tick, not the whole history.</summary>
    private async Task<IReadOnlyDictionary<Guid, SuiteTally>> LiveTalliesAsync(
        Guid projectId, IReadOnlyList<Guid> caseIds, IReadOnlyList<Guid> runIds, CancellationToken cancellationToken)
    {
        var byId = await statuses.ByIdAsync(projectId, cancellationToken);
        var groups = await db.Set<TestExecutionRow>()
            .Where(execution => execution.ProjectId == projectId
                && caseIds.Contains(execution.CaseId)
                && runIds.Contains(execution.RunId))
            .GroupBy(execution => new { execution.RunId, execution.StatusId })
            .Select(group => new
            {
                group.Key.RunId,
                group.Key.StatusId,
                Count = group.Count(),
                LastExecutedAt = group.Max(execution => execution.ExecutedAt),
            })
            .ToListAsync(cancellationToken);
        return groups.GroupBy(group => group.RunId)
            .ToDictionary(
                run => run.Key,
                run => new SuiteTally(
                    ExecutionViews.Tally(run.Select(group => (group.StatusId, group.Count)), byId),
                    Instant.Of(run.Max(group => group.LastExecutedAt)),
                    FrozenVersionNo: null));
    }

    /// <summary>
    /// A run with nothing recorded is still history and is dated by its start, then its creation. The version is the one the rollup
    /// froze, else the one in force at that instant; never the suite's version now.
    /// </summary>
    private static SuiteRunSummary Entry(
        TestRunRow run, SuiteTally tally, IReadOnlyList<VersionMark> marks, IReadOnlyDictionary<Guid, string> names)
    {
        var executedAt = tally.LastExecutedAt ?? Instant.Of(run.StartedAt ?? run.CreatedAt);
        return new SuiteRunSummary(
            names.GetValueOrDefault(run.ConfigurationId) ?? run.ConfigurationId.ToString("D"),
            tally.Counts,
            executedAt,
            run.ReleaseVersion,
            run.DeletedAt is not null,
            run.Id,
            run.Key,
            run.Name,
            tally.FrozenVersionNo ?? SuiteTallies.VersionAt(marks, executedAt));
    }
}
