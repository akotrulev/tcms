using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.Issues;

/// <summary>
/// <c>GET /issues/search</c> — issues by key prefix or title across the caller's projects (021 D-j), the Java
/// <c>IssueSearchService</c>. Every row comes from a project the caller was found to see, so an ungranted one contributes none.
/// Key-prefix hits come first: somebody typing <c>ACME-1</c> means the issue of that name.
/// </summary>
internal sealed class IssueSearchService(TcmsDbContext db, ProjectScope scope)
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 50;

    public async Task<IReadOnlyList<IssueSearchHit>> SearchAsync(
        Guid userId, string query, int? limit, CancellationToken cancellationToken)
    {
        var needle = query.Trim();
        if (needle.Length == 0)
        {
            return [];
        }

        var projects = (await scope.AllVisibleAsync(userId, cancellationToken)).ToDictionary(project => project.Id);
        var projectIds = projects.Keys.ToList();
        var catalogue = await IssueCatalogue.LoadAsync(db, projectIds, cancellationToken);
        var rows = await db.LiveIssues()
            .Where(issue => projectIds.Contains(issue.ProjectId))
            .Select(issue => new { issue.IssueKey, issue.Title, issue.TypeId, issue.StatusId, issue.ProjectId })
            .ToListAsync(cancellationToken);

        // Clamped rather than refused: a palette cannot act on a 400 from a keystroke.
        var cap = limit is { } asked && asked >= 1 ? Math.Min(asked, MaxLimit) : DefaultLimit;
        return rows
            .Select(row => new
            {
                Row = row,
                Rank = row.IssueKey.StartsWith(needle, StringComparison.OrdinalIgnoreCase) ? 0
                    : row.Title.Contains(needle, StringComparison.OrdinalIgnoreCase) ? 1
                    : 2,
            })
            .Where(hit => hit.Rank < 2)
            .OrderBy(hit => hit.Rank)
            .ThenBy(hit => projects[hit.Row.ProjectId].Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(hit => hit.Row.IssueKey.Length)
            .ThenBy(hit => hit.Row.IssueKey, StringComparer.Ordinal)
            .Take(cap)
            .Select(hit => new IssueSearchHit(
                hit.Row.IssueKey,
                hit.Row.ProjectId,
                projects[hit.Row.ProjectId].Name,
                IssueCatalogue.Ref(catalogue.Statuses[hit.Row.StatusId]),
                hit.Row.Title,
                IssueCatalogue.LevelOf(catalogue.Types[hit.Row.TypeId])))
            .ToList();
    }
}
