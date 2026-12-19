using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>ApprovalFacts</c> (<c>queries.tsv</c> <c>ApprovalFacts.java:108</c>): <c>stale_approval</c>, an approved case whose current version is
/// past the newest version a review signed. <c>review</c> belongs to <c>Tcms.Project</c>, so the SQL stays SQL (plan 027 D5).
/// </summary>
internal sealed class ApprovalFacts(TcmsDbContext db) : IApprovalFacts
{
    public Task<int> RecomputeStaleApprovalAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_health (
                    case_id, company_id, project_id,
                    stale_approval, computed_at)
            SELECT c.id, c.company_id, c.project_id,
                   c.lifecycle_status = 'APPROVED'
                       AND approved.version_no IS NOT NULL
                       AND approved.version_no < c.current_version_no,
                   {now}
              FROM test_case c
              LEFT JOIN LATERAL (
                       SELECT max(r.subject_version_no) AS version_no
                         FROM review r
                        WHERE r.subject_id = c.id
                          AND r.subject_type = 'CASE'
                          AND r.state = 'APPROVED'
                   ) approved ON true
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET stale_approval = EXCLUDED.stale_approval,
                   computed_at    = EXCLUDED.computed_at
            """,
            cancellationToken);
}
