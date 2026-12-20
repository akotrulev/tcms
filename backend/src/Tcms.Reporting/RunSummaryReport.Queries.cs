using Microsoft.EntityFrameworkCore;

namespace Tcms.Reporting;

/// <summary>
/// The four statements over <c>execution_fact</c>, the Java SQL as it is (plan 031 D7); the changes are the quoted column
/// aliases EF maps by and <c>IN (:ids)</c> written <c>= ANY(ids)</c>.
/// </summary>
internal sealed partial class RunSummaryReport
{
    /// <summary>
    /// The headline in one statement, not summed out of the breakdown: distinct cases do not add up across statuses. An empty
    /// quarantine set is an empty array, so the excluded figures equal the headline ones.
    /// </summary>
    private async Task<Totals> TotalsAsync(Guid projectId, Guid runId, Guid[] quarantined, CancellationToken cancellationToken)
    {
        // RunSummaryReport.java:392
        var rows = await db.Database.SqlQuery<Totals>($"""
            SELECT count(*)                                AS "Executions",
                   count(DISTINCT f.case_id)               AS "Cases",
                   count(*) FILTER (WHERE f.counts_as_pass) AS "Passed",
                   COALESCE(sum(f.duration_ms), 0)         AS "TotalDuration",
                   count(*) FILTER (WHERE f.case_id = ANY({quarantined}))            AS "QuarantinedExecutions",
                   count(DISTINCT f.case_id) FILTER (
                       WHERE f.case_id = ANY({quarantined}))                         AS "QuarantinedCases",
                   count(*) FILTER (
                       WHERE f.case_id = ANY({quarantined}) AND f.counts_as_pass)    AS "QuarantinedPassed"
              FROM execution_fact f
             WHERE f.project_id = {projectId}
               AND f.run_id = {runId}
            """).ToListAsync(cancellationToken);
        return rows[0];
    }

    private async Task<IReadOnlyList<StatusRow>> StatusesAsync(Guid projectId, Guid runId, CancellationToken cancellationToken)
    {
        // RunSummaryReport.java:430
        var rows = await db.Database.SqlQuery<StatusRow>($"""
            SELECT f.status_kind AS "Kind", count(*) AS "Executions"
              FROM execution_fact f
             WHERE f.project_id = {projectId}
               AND f.run_id = {runId}
             GROUP BY f.status_kind
            """).ToListAsync(cancellationToken);
        return [.. rows.OrderBy(row => ReportFigures.KindOrder(row.Kind))];
    }

    private Task<List<TesterRow>> TestersAsync(Guid projectId, Guid runId, CancellationToken cancellationToken) =>
        // RunSummaryReport.java:462
        db.Database.SqlQuery<TesterRow>($"""
            SELECT f.executed_by AS "UserId",
                   count(*)                                 AS "Executions",
                   count(*) FILTER (WHERE f.counts_as_pass) AS "Passed"
              FROM execution_fact f
             WHERE f.project_id = {projectId}
               AND f.run_id = {runId}
             GROUP BY f.executed_by
             ORDER BY count(*) DESC, f.executed_by NULLS LAST
            """).ToListAsync(cancellationToken);

    private Task<List<SuiteRow>> SuitesAsync(Guid projectId, Guid runId, CancellationToken cancellationToken) =>
        // RunSummaryReport.java:487
        db.Database.SqlQuery<SuiteRow>($"""
            SELECT f.suite_path::text AS "Path",
                   count(*)                                          AS "Executions",
                   count(*) FILTER (WHERE f.counts_as_pass)          AS "Passed",
                   count(*) FILTER (WHERE f.status_kind = 'FAILED')  AS "Failed"
              FROM execution_fact f
             WHERE f.project_id = {projectId}
               AND f.run_id = {runId}
             GROUP BY f.suite_path
             ORDER BY f.suite_path
            """).ToListAsync(cancellationToken);

    /// <summary><c>sum(bigint)</c> is <c>numeric</c>. The quarantined figures count cases quarantined now, not when they ran.</summary>
    private sealed record Totals(
        long Executions,
        long Cases,
        long Passed,
        decimal TotalDuration,
        long QuarantinedExecutions,
        long QuarantinedCases,
        long QuarantinedPassed)
    {
        public long TotalMs => (long)TotalDuration;

        public long TrustedExecutions => Executions - QuarantinedExecutions;

        public long TrustedPassed => Passed - QuarantinedPassed;
    }

    private sealed record StatusRow(string Kind, long Executions);

    private sealed record TesterRow(Guid? UserId, long Executions, long Passed);

    private sealed record SuiteRow(string? Path, long Executions, long Passed, long Failed);
}
