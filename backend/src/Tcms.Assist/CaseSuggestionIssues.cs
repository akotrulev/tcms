using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist;

/// <summary>
/// The issue case suggestions are asked for (plan 047), read from the tracker's <c>issue</c> table by SQL, since
/// <c>Tcms.Assist</c> does not map another module's table. Row-level security is the company. A deleted issue is no issue.
/// </summary>
internal sealed class CaseSuggestionIssues(TcmsDbContext db)
{
    /// <summary>The company's issue of that key, or null. Says nothing about reach.</summary>
    public async Task<CaseSuggestionIssue?> FindAsync(string key, CancellationToken cancellationToken) =>
        // A key with a NUL names no issue, and Postgres refuses it as a parameter.
        key.Contains('\0', StringComparison.Ordinal)
            ? null
            : (await db.Database.SqlQuery<CaseSuggestionIssue>(
                $"""
                 SELECT i.id AS "Id", i.project_id AS "ProjectId", i.issue_key AS "Key"
                   FROM issue i
                  WHERE i.issue_key = {key}
                    AND i.deleted_at IS NULL
                 """).ToListAsync(cancellationToken)).SingleOrDefault();
}

/// <summary>The issue a request is about: its id, its project and its key.</summary>
internal sealed record CaseSuggestionIssue(Guid Id, Guid ProjectId, string Key);
