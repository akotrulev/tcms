using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Execution.Statistics;

/// <summary>
/// The Java <c>RollupFacts</c>: the one place <c>execution</c> names a table <c>reporting</c> owns. The SQL is the Java's, each
/// with its <c>file:line</c>; the only changes are the column aliases EF maps by and <c>IN (:ids)</c> written <c>= ANY(@ids)</c>.
/// No company predicate, as in the Java: row-level security is the company. Neither rollup can answer a denominator.
/// </summary>
internal sealed class RollupFacts(TcmsDbContext db)
{
    public async Task<IReadOnlyList<SuiteRunRow>> SuiteRunSummariesAsync(Guid suiteId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/RollupFacts.java:92
        await db.Database.SqlQueryRaw<SuiteRunRow>(
            """
            SELECT s.run_id AS "RunId", s.configuration_id AS "ConfigurationId", s.suite_version_no AS "SuiteVersionNo",
                   s.passed AS "Passed", s.failed AS "Failed", s.blocked AS "Blocked", s.skipped AS "Skipped",
                   s.not_run AS "NotRun", s.total AS "Total", s.last_executed_at AS "LastExecutedAt",
                   s.updated_at AS "UpdatedAt"
              FROM suite_run_summary s
             WHERE s.suite_id = @suiteId
            """,
            new NpgsqlParameter<Guid>("suiteId", suiteId))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The runs holding an execution of these cases that the rollup has not summarised for this suite yet. Served from the
    /// rollup alone, a suite's history would miss its newest run entirely.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> RunsWithoutSummaryAsync(
        IReadOnlyCollection<Guid> caseIds, Guid suiteId, CancellationToken cancellationToken) =>
        caseIds.Count == 0
            ? []
            // backend/src/main/java/com/tcms/execution/RollupFacts.java:147
            : await db.Database.SqlQueryRaw<Guid>(
                """
                SELECT DISTINCT e.run_id AS "Value"
                  FROM test_execution e
                 WHERE e.case_id = ANY(@caseIds)
                   AND NOT EXISTS (SELECT 1 FROM suite_run_summary s
                                    WHERE s.run_id = e.run_id
                                      AND s.suite_id = @suiteId)
                """,
                new NpgsqlParameter<Guid[]>("caseIds", [.. caseIds]),
                new NpgsqlParameter<Guid>("suiteId", suiteId))
                .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PlanSnapshotRow>> PlanSnapshotAsync(Guid planId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/RollupFacts.java:184
        await db.Database.SqlQueryRaw<PlanSnapshotRow>(
            """
            SELECT ps.execution_id AS "ExecutionId", ps.case_id AS "CaseId", ps.configuration_id AS "ConfigurationId",
                   ps.status_kind AS "StatusKind", ps.executed_at AS "ExecutedAt", ps.updated_at AS "UpdatedAt"
              FROM plan_snapshot ps
             WHERE ps.plan_id = @planId
            """,
            new NpgsqlParameter<Guid>("planId", planId))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Pass rate per run of one plan, from the fact log: only verdicts count, a run's instant is its last result, and a run with
    /// nothing recorded is absent.
    /// </summary>
    public async Task<IReadOnlyList<PlanTrendRow>> PlanTrendAsync(Guid planId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/RollupFacts.java:237
        await db.Database.SqlQueryRaw<PlanTrendRow>(
            """
            SELECT r.key                                            AS "RunKey",
                   max(f.executed_at)                               AS "ExecutedAt",
                   count(*) FILTER (WHERE f.status_kind = 'PASSED') AS "Passed",
                   count(*)                                         AS "Executed"
              FROM execution_fact f
              JOIN test_run r ON r.id = f.run_id
             WHERE f.plan_id = @planId
               AND r.deleted_at IS NULL
               AND f.status_kind NOT IN ('UNTESTED', 'RETEST', 'WIP')
             GROUP BY r.id, r.key
            """,
            new NpgsqlParameter<Guid>("planId", planId))
            .ToListAsync(cancellationToken);
}
