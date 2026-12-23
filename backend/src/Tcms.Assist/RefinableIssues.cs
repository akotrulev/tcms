using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist;

/// <summary>
/// The issue a proposal is asked about, with what decides whether it can be refined. The Tracker owns these rows and says the
/// same of them in its <c>RefinementRules</c>; a module references no other, so this one reads them itself (plan 048 D6).
/// </summary>
internal sealed record RefinableIssue(
    Guid Id,
    Guid ProjectId,
    string Key,
    bool NeedsRefinement,
    bool Done,
    string? ReleaseStatus,
    string? ReleaseVersion);

/// <summary>That read. It says nothing about who may see the issue.</summary>
internal sealed class RefinableIssues(TcmsDbContext db)
{
    /// <summary>The live issue the key names, or null. Row-level security keeps it to the caller's company.</summary>
    public Task<RefinableIssue?> FindAsync(string key, CancellationToken cancellationToken) =>
        db.Database
            .SqlQuery<RefinableIssue>(
                $"""
                 SELECT i.id AS "Id", i.project_id AS "ProjectId", i.issue_key AS "Key",
                        t.needs_refinement AS "NeedsRefinement", s.kind = 'DONE' AS "Done",
                        r.status AS "ReleaseStatus", r.version AS "ReleaseVersion"
                   FROM issue i
                   JOIN issue_type t ON t.id = i.type_id
                   JOIN issue_status s ON s.id = i.status_id
                   LEFT JOIN release r ON r.id = i.release_id
                  WHERE i.issue_key = {key} AND i.deleted_at IS NULL
                 """)
            .SingleOrDefaultAsync(cancellationToken);
}
