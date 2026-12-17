using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>OwnerStanding</c> (<c>queries.tsv</c> <c>OwnerStanding.java:141</c>): <c>orphaned</c>, a case whose owner has no membership of its company,
/// a removed one, or a deactivated account. <c>company_membership</c> and <c>app_user</c> are <c>Tcms.Identity</c>'s tables (plan 027 D5).
/// </summary>
internal sealed class OwnerStanding(TcmsDbContext db) : IOwnerStanding
{
    public Task<int> RecomputeOrphanedAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_health (
                    case_id, company_id, project_id,
                    orphaned, computed_at)
            SELECT c.id, c.company_id, c.project_id,
                   c.owner_id IS NOT NULL
                       AND (m.user_id IS NULL
                            OR m.status = 'REMOVED'
                            OR u.status = 'DEACTIVATED'),
                   {now}
              FROM test_case c
              LEFT JOIN company_membership m
                     ON m.user_id = c.owner_id
                    AND m.company_id = c.company_id
              LEFT JOIN app_user u ON u.id = c.owner_id
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET orphaned    = EXCLUDED.orphaned,
                   computed_at = EXCLUDED.computed_at
            """,
            cancellationToken);
}
