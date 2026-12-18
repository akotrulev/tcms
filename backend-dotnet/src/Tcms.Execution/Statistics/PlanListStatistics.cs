using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Execution.Plans;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Statistics;

/// <summary>
/// The pass rate, coverage and exit criteria of a page of plans — the Java <c>PlanListStatistics</c>, two queries for the whole
/// page. Always the <c>LATEST</c> policy, the list having nowhere to state one, and always live.
/// </summary>
internal sealed class PlanListStatistics(TcmsDbContext db, ICaseFacts cases)
{
    public async Task<IReadOnlyDictionary<Guid, PlanMeasures>> ForPlansAsync(
        Guid projectId, IReadOnlyList<TestPlanRow> plans, CancellationToken cancellationToken)
    {
        if (plans.Count == 0)
        {
            return new Dictionary<Guid, PlanMeasures>();
        }

        Guid[] planIds = [.. plans.Select(plan => plan.Id)];
        var scopes = await cases.CaseIdsByPlansAsync(projectId, planIds, cancellationToken);
        var results = (await LatestResultsAsync(projectId, planIds, cancellationToken))
            .GroupBy(row => row.PlanId)
            .ToDictionary(group => group.Key, group => group.ToDictionary(row => row.CaseId));

        return plans.ToDictionary(
            plan => plan.Id,
            plan => PlanMeasures.Of(
                PlanCriteria.Parse(plan.ExitCriteria),
                scopes.GetValueOrDefault(plan.Id) ?? new HashSet<Guid>(),
                results.GetValueOrDefault(plan.Id) ?? []));
    }

    /// <summary>
    /// One row per plan and recorded case: the newest result's kind, and whether any result was a verdict. A case that passed and
    /// was then moved to retest is covered and not passing. Deleted runs are left out.
    /// </summary>
    private async Task<IReadOnlyList<LatestResult>> LatestResultsAsync(
        Guid projectId, Guid[] planIds, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/PlanListStatistics.java:228
        await db.Database.SqlQueryRaw<LatestResult>(
            """
            SELECT r.plan_id AS "PlanId",
                   e.case_id AS "CaseId",
                   (array_agg(s.kind ORDER BY e.executed_at DESC, e.id DESC))[1] AS "LatestKind",
                   bool_or(s.kind NOT IN ('UNTESTED', 'RETEST', 'WIP')) AS "Covered"
              FROM test_execution e
              JOIN test_run r ON r.id = e.run_id AND r.deleted_at IS NULL
              JOIN case_status s ON s.id = e.status_id
             WHERE e.project_id = @projectId
               AND r.plan_id = ANY(@planIds)
               AND e.status_id IS NOT NULL
               AND e.executed_at IS NOT NULL
             GROUP BY r.plan_id, e.case_id
            """,
            new NpgsqlParameter<Guid>("projectId", projectId),
            new NpgsqlParameter<Guid[]>("planIds", planIds))
            .ToListAsync(cancellationToken);
}
