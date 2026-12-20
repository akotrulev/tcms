using Microsoft.EntityFrameworkCore;

namespace Tcms.Reporting;

/// <summary>
/// The three statements that fill <c>execution_fact</c> and the signals read off it, the Java SQL as it is (plan 031 D3). None
/// names a company: <c>FORCE ROW LEVEL SECURITY</c> bounds both the read and the write to the scope's.
/// </summary>
internal sealed partial class ExecutionSource
{
    /// <summary>Upserts one fact per recorded execution. A fact's dimensions are written once; only the result columns move.</summary>
    public Task<int> ProjectRecordedExecutionsAsync(CancellationToken cancellationToken) =>
        // ExecutionSource.java:201
        db.Database.ExecuteSqlAsync(
            $$"""
            INSERT INTO execution_fact (
                    execution_id, company_id, project_id, case_id, case_version_id,
                    suite_id, suite_path, plan_id, run_id, configuration_id,
                    release_version, release_sort_key, status_kind, counts_as_pass,
                    automation_status, source, executed_by, executed_at, duration_ms,
                    test_type_id, test_level_id, feature_ids)
            SELECT e.id, e.company_id, e.project_id, e.case_id, e.case_version_id,
                   c.suite_id, ('s' || s.key_seq)::ltree, r.plan_id, e.run_id, r.configuration_id,
                   e.release_version, e.release_sort_key, st.kind, st.counts_as_pass,
                   c.automation_status, r.source, e.executed_by, e.executed_at, e.duration_ms,
                   cls.test_type_id, cls.test_level_id, cls.feature_ids
              FROM test_execution e
              JOIN test_run     r  ON r.id  = e.run_id
              JOIN test_case    c  ON c.id  = e.case_id
              LEFT JOIN suite   s  ON s.id  = c.suite_id
              JOIN case_status  st ON st.id = e.status_id
              LEFT JOIN LATERAL (
                       SELECT (array_agg(cc.value_id ORDER BY cc.value_id)
                                   FILTER (WHERE d.key = 'test_type'))[1]  AS test_type_id,
                              (array_agg(cc.value_id ORDER BY cc.value_id)
                                   FILTER (WHERE d.key = 'test_level'))[1] AS test_level_id,
                              COALESCE(
                                  array_agg(cc.value_id ORDER BY cc.value_id)
                                      FILTER (WHERE d.key = 'feature'),
                                  '{}'::uuid[]) AS feature_ids
                         FROM case_classification cc
                         JOIN classification_dimension d ON d.id = cc.dimension_id
                        WHERE cc.case_id = c.id
                   ) cls ON true
                ON CONFLICT (execution_id) DO UPDATE
               SET status_kind      = EXCLUDED.status_kind,
                   counts_as_pass   = EXCLUDED.counts_as_pass,
                   executed_by      = EXCLUDED.executed_by,
                   executed_at      = EXCLUDED.executed_at,
                   duration_ms      = EXCLUDED.duration_ms,
                   release_version  = EXCLUDED.release_version,
                   release_sort_key = EXCLUDED.release_sort_key
            """,
            cancellationToken);

    /// <summary>Re-derives <c>case_health.failing_repeatedly</c> and <c>computed_at</c> for every live case, and no other column.</summary>
    public Task<int> RecomputeFailingRepeatedlyAsync(int window, DateTimeOffset now, CancellationToken cancellationToken) =>
        // ExecutionSource.java:577
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_health (
                    case_id, company_id, project_id, failing_repeatedly, computed_at)
            SELECT c.id, c.company_id, c.project_id, recent.failing, {now}
              FROM test_case c
              LEFT JOIN LATERAL (
                       SELECT count(*) FILTER (WHERE f.status_kind = 'FAILED')
                                  = CAST({window} AS bigint) AS failing
                         FROM (SELECT ef.status_kind
                                 FROM execution_fact ef
                                WHERE ef.case_id = c.id
                                ORDER BY ef.executed_at DESC NULLS LAST, ef.execution_id DESC
                                LIMIT CAST({window} AS bigint)) f
                   ) recent ON true
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET failing_repeatedly = EXCLUDED.failing_repeatedly,
                   computed_at        = EXCLUDED.computed_at
            """,
            cancellationToken);

    /// <summary>Re-derives every live case's flake evidence; the quarantine columns of <c>case_flake</c> are never written.</summary>
    public Task<int> RecomputeFlakeScoresAsync(DateTimeOffset cutoff, int minimumTransitions, DateTimeOffset now, CancellationToken cancellationToken) =>
        // ExecutionSource.java:728
        db.Database.ExecuteSqlAsync(
            $"""
            WITH outcomes AS (
                SELECT ef.case_id,
                       ef.configuration_id,
                       ef.case_version_id,
                       ef.executed_at,
                       ef.status_kind = 'PASSED' AS passed,
                       lag(ef.status_kind = 'PASSED') OVER (
                           PARTITION BY ef.case_id, ef.configuration_id, ef.case_version_id
                           ORDER BY ef.executed_at, ef.execution_id) AS previous_passed
                  FROM execution_fact ef
                 WHERE ef.executed_at IS NOT NULL
                   AND ef.executed_at >= {cutoff}
                   AND ef.status_kind IN ('PASSED', 'FAILED')
            )
            , per_case AS (
                SELECT o.case_id,
                       count(*)                                                AS executions,
                       count(*) FILTER (
                           WHERE o.previous_passed IS NOT NULL)                AS transitions,
                       count(*) FILTER (
                           WHERE o.previous_passed IS NOT NULL
                             AND o.previous_passed <> o.passed)                AS alternations,
                       count(DISTINCT (o.configuration_id, o.case_version_id)) AS cells,
                       max(o.executed_at) FILTER (
                           WHERE o.previous_passed IS NOT NULL
                             AND o.previous_passed <> o.passed)                AS last_alternation_at
                  FROM outcomes o
                 GROUP BY o.case_id
            )
            INSERT INTO case_flake (
                    case_id, company_id, project_id,
                    executions, transitions, alternations, cells,
                    flake_score, last_alternation_at, computed_at)
            SELECT c.id, c.company_id, c.project_id,
                   coalesce(p.executions, 0),
                   coalesce(p.transitions, 0),
                   coalesce(p.alternations, 0),
                   coalesce(p.cells, 0),
                   CASE WHEN coalesce(p.transitions, 0) >= CAST({minimumTransitions} AS bigint)
                        THEN round(p.alternations::numeric / p.transitions, 4)
                        END,
                   p.last_alternation_at,
                   {now}
              FROM test_case c
              LEFT JOIN per_case p ON p.case_id = c.id
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET executions          = EXCLUDED.executions,
                   transitions         = EXCLUDED.transitions,
                   alternations        = EXCLUDED.alternations,
                   cells               = EXCLUDED.cells,
                   flake_score         = EXCLUDED.flake_score,
                   last_alternation_at = EXCLUDED.last_alternation_at,
                   computed_at         = EXCLUDED.computed_at
            """,
            cancellationToken);
}
