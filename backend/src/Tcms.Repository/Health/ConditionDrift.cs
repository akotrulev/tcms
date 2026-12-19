using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>ConditionDrift</c> (<c>queries.tsv</c> <c>ConditionDrift.java:121</c>): <c>condition_drift</c>, the newest version's condition snapshot
/// against the live library — a condition retired, retitled or rewritten since the case was last saved. It reads the snapshot's JSON, so it is SQL (plan 027 D5).
/// </summary>
internal sealed class ConditionDrift(TcmsDbContext db) : IConditionDrift
{
    public Task<int> RecomputeConditionDriftAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_health (
                    case_id, company_id, project_id,
                    condition_drift, computed_at)
            SELECT c.id, c.company_id, c.project_id,
                   coalesce(drift.drifted, false),
                   {now}
              FROM test_case c
              LEFT JOIN LATERAL (
                       SELECT v.snapshot
                         FROM test_case_version v
                        WHERE v.case_id = c.id
                        ORDER BY v.version_no DESC
                        LIMIT 1
                   ) newest ON true
              LEFT JOIN LATERAL (
                       SELECT bool_or(
                                  lib.id IS NULL
                                  OR lib.title IS DISTINCT FROM snap.entry ->> 'title'
                                  OR lib.body  IS DISTINCT FROM snap.entry ->  'body'
                              ) AS drifted
                         FROM jsonb_array_elements(
                                  coalesce(newest.snapshot -> 'preconditions', '[]'::jsonb)
                               || coalesce(newest.snapshot -> 'postconditions', '[]'::jsonb)
                              ) AS snap(entry)
                         LEFT JOIN condition lib
                                ON lib.id = CAST(snap.entry ->> 'conditionId' AS uuid)
                               AND lib.deleted_at IS NULL
                        WHERE snap.entry ->> 'conditionId' IS NOT NULL
                   ) drift ON true
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET condition_drift = EXCLUDED.condition_drift,
                   computed_at     = EXCLUDED.computed_at
            """,
            cancellationToken);
}
