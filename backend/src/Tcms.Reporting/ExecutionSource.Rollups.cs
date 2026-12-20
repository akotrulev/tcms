using Microsoft.EntityFrameworkCore;

namespace Tcms.Reporting;

/// <summary>
/// The four rollup statements over <c>suite_run_summary</c> and <c>plan_snapshot</c>, the Java SQL as it is (plan 031 D3). A suite
/// summary is history (membership frozen on insert, never deleted); a plan snapshot is current state (every column moves, and it
/// is pruned).
/// </summary>
internal sealed partial class ExecutionSource
{
    /// <summary>Inserts a summary per run, suite and configuration not yet summarised, freezing the suite's membership as it is now.</summary>
    public Task<int> InsertNewSuiteRunSummariesAsync(CancellationToken cancellationToken) =>
        // ExecutionSource.java:866
        db.Database.ExecuteSqlAsync(
            $$"""
            INSERT INTO suite_run_summary (
                    company_id, run_id, suite_id, configuration_id, suite_version_no,
                    passed, failed, blocked, skipped, not_run, total,
                    membership_snapshot, last_executed_at, updated_at)
            SELECT m.company_id, m.run_id, m.suite_id, m.configuration_id,
                   COALESCE((SELECT max(v.version_no) FROM suite_version v
                              WHERE v.suite_id = m.suite_id
                                AND m.last_executed_at IS NOT NULL
                                AND v.created_at <= m.last_executed_at), 1),
                   m.passed, m.failed, m.blocked, m.skipped, m.not_run, m.total,
                   m.case_ids, m.last_executed_at, now()
              FROM (
                    SELECT e.company_id,
                           e.run_id,
                           s.id AS suite_id,
                           r.configuration_id,
                           count(*) FILTER (WHERE st.kind = 'PASSED')  AS passed,
                           count(*) FILTER (WHERE st.kind = 'FAILED')  AS failed,
                           count(*) FILTER (WHERE st.kind = 'BLOCKED') AS blocked,
                           count(*) FILTER (WHERE st.kind = 'SKIPPED') AS skipped,
                           count(*) FILTER (WHERE st.kind IS NULL
                                               OR st.kind IN ('UNTESTED','RETEST','WIP'))
                                                                       AS not_run,
                           count(*)                                    AS total,
                           max(e.executed_at)                          AS last_executed_at,
                           to_jsonb(array_agg(e.case_id ORDER BY e.case_id)) AS case_ids
                      FROM test_execution e
                      JOIN test_run  r ON r.id = e.run_id
                      JOIN test_case c ON c.id = e.case_id
                      JOIN suite     s ON s.project_id = e.project_id
                      LEFT JOIN case_status st ON st.id = e.status_id
                     WHERE ( c.suite_id = s.id
                             OR EXISTS (SELECT 1 FROM suite_case sc
                                         WHERE sc.suite_id = s.id AND sc.case_id = c.id)
                             OR EXISTS (SELECT 1 FROM suite_tag_rule tr
                                          JOIN case_tag ct ON ct.tag = tr.tag
                                                          AND ct.case_id = c.id
                                         WHERE tr.suite_id = s.id) )
                     GROUP BY e.company_id, e.run_id, s.id, r.configuration_id
                   ) m
                ON CONFLICT (run_id, suite_id, configuration_id) DO NOTHING
            """,
            cancellationToken);

    /// <summary>Re-tallies existing summaries over their frozen membership, touching only those whose figures moved.</summary>
    public Task<int> CorrectSuiteRunCountsAsync(CancellationToken cancellationToken) =>
        // ExecutionSource.java:938
        db.Database.ExecuteSqlAsync(
            $$"""
            UPDATE suite_run_summary srs
               SET passed = t.passed, failed = t.failed, blocked = t.blocked,
                   skipped = t.skipped, not_run = t.not_run, total = t.total,
                   -- Moves with the counts and is NOT frozen with the membership: it describes
                   -- the results, not the composition. An amended verdict changes when the
                   -- run's last result landed, and the page sorts by that.
                   last_executed_at = t.last_executed_at,
                   updated_at = now()
              FROM (
                    SELECT s.run_id, s.suite_id, s.configuration_id,
                           max(e.executed_at)                          AS last_executed_at,
                           count(*) FILTER (WHERE st.kind = 'PASSED')  AS passed,
                           count(*) FILTER (WHERE st.kind = 'FAILED')  AS failed,
                           count(*) FILTER (WHERE st.kind = 'BLOCKED') AS blocked,
                           count(*) FILTER (WHERE st.kind = 'SKIPPED') AS skipped,
                           count(*) FILTER (WHERE st.kind IS NULL
                                               OR st.kind IN ('UNTESTED','RETEST','WIP'))
                                                                       AS not_run,
                           count(*)                                    AS total
                      FROM suite_run_summary s
                      JOIN LATERAL jsonb_array_elements_text(s.membership_snapshot) AS mc(id)
                                ON true
                      JOIN test_execution e ON e.run_id = s.run_id
                                           AND e.case_id = CAST(mc.id AS uuid)
                      LEFT JOIN case_status st ON st.id = e.status_id
                     GROUP BY s.run_id, s.suite_id, s.configuration_id
                   ) t
             WHERE srs.run_id = t.run_id
               AND srs.suite_id = t.suite_id
               AND srs.configuration_id = t.configuration_id
               AND (srs.passed, srs.failed, srs.blocked, srs.skipped, srs.not_run, srs.total,
                    srs.last_executed_at)
                   IS DISTINCT FROM
                   (CAST(t.passed AS int), CAST(t.failed AS int), CAST(t.blocked AS int),
                    CAST(t.skipped AS int), CAST(t.not_run AS int), CAST(t.total AS int),
                    t.last_executed_at)
            """,
            cancellationToken);

    /// <summary>Upserts the latest result per plan, case and configuration over the plan's scope.</summary>
    public Task<int> RefreshPlanSnapshotAsync(CancellationToken cancellationToken) =>
        // ExecutionSource.java:1034
        db.Database.ExecuteSqlAsync(
            $$"""
            INSERT INTO plan_snapshot (
                    company_id, plan_id, case_id, configuration_id, execution_id,
                    status_kind, counts_as_pass, executed_at, release_version, updated_at)
            SELECT DISTINCT ON (i.plan_id, e.case_id, r.configuration_id)
                   e.company_id, i.plan_id, e.case_id, r.configuration_id, e.id,
                   st.kind, st.counts_as_pass, e.executed_at, e.release_version, now()
              FROM plan_scope_item i
              JOIN test_plan p ON p.id = i.plan_id
              LEFT JOIN suite s ON s.id = i.suite_id
              JOIN test_case c ON c.project_id = p.project_id
                              AND c.deleted_at IS NULL
                              AND ( (i.case_id IS NOT NULL AND c.id = i.case_id)
                                 OR (i.suite_id IS NOT NULL
                                     AND ( c.suite_id = s.id
                                           OR EXISTS (SELECT 1 FROM suite_case sc
                                                       WHERE sc.suite_id = s.id
                                                         AND sc.case_id = c.id)
                                           OR EXISTS (SELECT 1 FROM suite_tag_rule tr
                                                        JOIN case_tag ct ON ct.tag = tr.tag
                                                                        AND ct.case_id = c.id
                                                       WHERE tr.suite_id = s.id) ))
                                 OR (i.tag IS NOT NULL
                                     AND EXISTS (SELECT 1 FROM case_tag pt
                                                  WHERE pt.case_id = c.id
                                                    AND pt.tag = i.tag)) )
              JOIN test_execution e ON e.case_id = c.id
              JOIN test_run       r ON r.id = e.run_id
                                   AND r.plan_id = i.plan_id
                                   AND r.deleted_at IS NULL
              JOIN case_status   st ON st.id = e.status_id
             ORDER BY i.plan_id, e.case_id, r.configuration_id,
                      e.executed_at DESC NULLS LAST, e.id DESC
                ON CONFLICT (plan_id, case_id, configuration_id) DO UPDATE
               SET execution_id    = EXCLUDED.execution_id,
                   status_kind     = EXCLUDED.status_kind,
                   counts_as_pass  = EXCLUDED.counts_as_pass,
                   executed_at     = EXCLUDED.executed_at,
                   release_version = EXCLUDED.release_version,
                   updated_at      = now()
             -- Only when something actually moved, for correctSuiteRunCounts' reason: this
             -- column is served as `computedAt`, and a tick that rewrote every row would make
             -- the freshness field always say "just now", which is a freshness field that says
             -- nothing on the screen §6p calls the most dangerous in the product.
             WHERE (plan_snapshot.execution_id, plan_snapshot.status_kind,
                    plan_snapshot.counts_as_pass, plan_snapshot.executed_at,
                    plan_snapshot.release_version)
                   IS DISTINCT FROM
                   (EXCLUDED.execution_id, EXCLUDED.status_kind, EXCLUDED.counts_as_pass,
                    EXCLUDED.executed_at, EXCLUDED.release_version)
            """,
            cancellationToken);

    /// <summary>Deletes snapshot rows that left their plan's scope or lost their execution.</summary>
    public Task<int> PrunePlanSnapshotAsync(CancellationToken cancellationToken) =>
        // ExecutionSource.java:1116
        db.Database.ExecuteSqlAsync(
            $$"""
            DELETE FROM plan_snapshot ps
             WHERE NOT EXISTS (
                       SELECT 1
                         FROM plan_scope_item i
                         JOIN test_plan p ON p.id = i.plan_id
                         LEFT JOIN suite s ON s.id = i.suite_id
                         JOIN test_case c ON c.id = ps.case_id
                                         AND c.project_id = p.project_id
                                         AND c.deleted_at IS NULL
                                         AND ( (i.case_id IS NOT NULL AND c.id = i.case_id)
                                            OR (i.suite_id IS NOT NULL
                                                AND ( c.suite_id = s.id
                                                      OR EXISTS (SELECT 1 FROM suite_case sc
                                                                  WHERE sc.suite_id = s.id
                                                                    AND sc.case_id = c.id)
                                                      OR EXISTS (SELECT 1 FROM suite_tag_rule tr
                                                                   JOIN case_tag ct
                                                                        ON ct.tag = tr.tag
                                                                       AND ct.case_id = c.id
                                                                  WHERE tr.suite_id = s.id) ))
                                            OR (i.tag IS NOT NULL
                                                AND EXISTS (SELECT 1 FROM case_tag pt
                                                             WHERE pt.case_id = c.id
                                                               AND pt.tag = i.tag)) )
                        WHERE i.plan_id = ps.plan_id)
                OR NOT EXISTS (SELECT 1 FROM test_execution e
                                WHERE e.id = ps.execution_id)
            """,
            cancellationToken);
}
