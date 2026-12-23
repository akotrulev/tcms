using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Proposals;

/// <summary>
/// The issues proposals are made for (plan 047), read from the tracker's <c>issue</c> table by SQL, since
/// <c>Tcms.Repository</c> does not map another module's table. Row-level security is the company. A deleted issue is no issue.
/// </summary>
internal sealed class ProposalIssues(TcmsDbContext db)
{
    /// <summary>The project's issue of that key, or null. Says nothing about reach.</summary>
    public async Task<ProposalIssue?> FindAsync(Guid projectId, string key, CancellationToken cancellationToken) =>
        Storable(key)
            ? (await db.Database.SqlQuery<ProposalIssue>(
                $"""
                 SELECT i.id AS "Id", i.area_id AS "AreaId"
                   FROM issue i
                  WHERE i.project_id = {projectId}
                    AND i.issue_key = {key}
                    AND i.deleted_at IS NULL
                 """).ToListAsync(cancellationToken)).SingleOrDefault()
            : null;

    /// <summary>
    /// <see cref="FindAsync"/>, holding the issue's row until the caller's transaction ends, so the proposals waiting for one
    /// issue are counted and added to one filing at a time.
    /// </summary>
    public async Task<ProposalIssue?> LockAsync(Guid projectId, string key, CancellationToken cancellationToken) =>
        Storable(key)
            ? (await db.Database.SqlQuery<ProposalIssue>(
                $"""
                 SELECT i.id AS "Id", i.area_id AS "AreaId"
                   FROM issue i
                  WHERE i.project_id = {projectId}
                    AND i.issue_key = {key}
                    AND i.deleted_at IS NULL
                    FOR NO KEY UPDATE
                 """).ToListAsync(cancellationToken)).SingleOrDefault()
            : null;

    /// <summary>The key of each of <paramref name="issueIds"/> that is still an issue.</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> KeysAsync(
        IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        if (issueIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var ids = issueIds.ToArray();
        var rows = await db.Database.SqlQuery<IssueKeyRow>(
            $"""
             SELECT i.id AS "Id", i.issue_key AS "Key"
               FROM issue i
              WHERE i.id = ANY({ids})
                AND i.deleted_at IS NULL
             """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => row.Key);
    }

    /// <summary>A key with a NUL names no issue, and Postgres refuses it as a parameter.</summary>
    private static bool Storable(string key) => !key.Contains('\0', StringComparison.Ordinal);

    private sealed record IssueKeyRow(Guid Id, string Key);
}

/// <summary>The issue a proposal is filed for: its id and its area, if it has one.</summary>
internal sealed record ProposalIssue(Guid Id, Guid? AreaId);
