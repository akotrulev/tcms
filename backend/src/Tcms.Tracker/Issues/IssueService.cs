using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using IssueView = Tcms.Http.Contract.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Issues;

/// <summary>
/// The reads of the Java <c>IssueService</c>: one project's work table and one issue by key. Both are gated on visibility alone:
/// every role holds <c>project:read</c>, so there is no 403.
/// </summary>
internal sealed class IssueService(TcmsDbContext db, ProjectScope scope, IssueViews views)
{
    /// <summary>Null when the project is not reachable; empty when it is and nothing matches.</summary>
    public async Task<IReadOnlyList<IssueSummary>?> ListAsync(
        Guid userId, Guid projectId, IssueFilter filter, CancellationToken cancellationToken)
    {
        if (await scope.VisibleAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return null;
        }

        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var typeIds = filter.Level is { } level
            ? catalogue.Types.Values.Where(type => IssueCatalogue.LevelOf(type) == level).Select(type => type.Id).ToList()
            : null;

        Guid? parentId = null;
        if ((filter.ParentKey ?? filter.EpicKey) is { } key)
        {
            // A key naming nothing in this project is an empty table: a 404 would say the project was unreachable.
            if (await ParentOfAsync(project, key, cancellationToken) is not { } parent)
            {
                return [];
            }

            parentId = parent;
        }

        var matched = await db.LiveIssues().Filtered(project.Id, filter, typeIds, parentId).AsNoTracking().ToListAsync(cancellationToken);
        var ordered = IssueSort.Apply(matched, filter.Sort, statusId => catalogue.Statuses[statusId].Position);
        return await views.SummariesAsync(ordered, project, catalogue, cancellationToken);
    }

    /// <summary>Null when the key names nothing or its project is not reachable.</summary>
    public async Task<IssueView?> FindAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        await db.LiveIssues().AsNoTracking().SingleOrDefaultAsync(issue => issue.IssueKey == key, cancellationToken) is { } issue
        && await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is { } project
            ? await views.ViewOfAsync(userId, issue, project, cancellationToken)
            : null;

    private async Task<Guid?> ParentOfAsync(ProjectEntity project, string key, CancellationToken cancellationToken)
    {
        var wanted = key.Trim();
        return await db.LiveIssues()
            .Where(issue => issue.ProjectId == project.Id && issue.IssueKey == wanted)
            .Select(issue => (Guid?)issue.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
