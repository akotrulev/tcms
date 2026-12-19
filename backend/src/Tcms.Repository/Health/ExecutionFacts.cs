using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>ExecutionFacts</c>: the two statements that read <c>test_execution</c>, <c>test_run</c> and <c>configuration</c> — tables other modules own, so
/// the Java SQL runs as it is (plan 027 D5; <c>queries.tsv</c> <c>ExecutionFacts.java:204</c> and <c>:332</c>). Each is one
/// <c>INSERT … ON CONFLICT DO UPDATE</c> that owns its columns of the shared <c>case_health</c> row and no other. They run on the scope's connection and
/// transaction; the company is the row-level-security policy's, set by the scope's company context.
/// </summary>
internal sealed class ExecutionFacts(TcmsDbContext db) : IExecutionFacts
{
    public Task<int> RecomputeExecutionSignalsAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_health (
                    case_id, company_id, project_id,
                    never_executed, long_unexecuted,
                    last_status_kind, last_executed_at, last_release_version,
                    last_configuration_name,
                    computed_at)
            SELECT c.id, c.company_id, c.project_id,
                   last_run.at IS NULL,
                   last_run.at IS NOT NULL AND last_run.at < {cutoff},
                   last_run.kind,
                   last_run.at,
                   last_run.release_version,
                   last_run.configuration_name,
                   {now}
              FROM test_case c
              LEFT JOIN LATERAL (
                       SELECT e.executed_at AS at,
                              s.kind        AS kind,
                              e.release_version,
                              cfg.name      AS configuration_name
                         FROM test_execution e
                         JOIN case_status s ON s.id = e.status_id
                         JOIN test_run    r ON r.id = e.run_id
                         JOIN configuration cfg ON cfg.id = r.configuration_id
                        WHERE e.case_id = c.id
                          AND e.status_id IS NOT NULL
                          AND e.executed_at IS NOT NULL
                        ORDER BY e.executed_at DESC, e.id DESC
                        LIMIT 1
                   ) last_run ON true
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET never_executed       = EXCLUDED.never_executed,
                   long_unexecuted      = EXCLUDED.long_unexecuted,
                   last_status_kind     = EXCLUDED.last_status_kind,
                   last_executed_at     = EXCLUDED.last_executed_at,
                   last_release_version = EXCLUDED.last_release_version,
                   last_configuration_name = EXCLUDED.last_configuration_name,
                   computed_at          = EXCLUDED.computed_at
            """,
            cancellationToken);

    public Task<int> RecomputeAutomationDriftAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_health (
                    case_id, company_id, project_id,
                    stale_automation, undeclared_automation, computed_at)
            SELECT c.id, c.company_id, c.project_id,
                   c.automation_status =  'AUTOMATED'
                       AND last_ci.at IS NOT NULL AND last_ci.at <  {cutoff},
                   c.automation_status <> 'AUTOMATED'
                       AND last_ci.at IS NOT NULL AND last_ci.at >= {cutoff},
                   {now}
              FROM test_case c
              LEFT JOIN LATERAL (
                       SELECT max(e.executed_at) AS at
                         FROM test_execution e
                         JOIN test_run r ON r.id = e.run_id
                        WHERE e.case_id = c.id
                          AND e.status_id IS NOT NULL
                          AND r.source = 'INGESTED'
                   ) last_ci ON true
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET stale_automation      = EXCLUDED.stale_automation,
                   undeclared_automation = EXCLUDED.undeclared_automation,
                   computed_at           = EXCLUDED.computed_at
            """,
            cancellationToken);
}
