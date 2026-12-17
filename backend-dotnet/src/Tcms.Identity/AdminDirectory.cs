using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Identity;

/// <summary>
/// The reach question of the Java <c>AdminDirectoryService.reachOf</c>, as far as plan 026 B2 needs it: whether the
/// caller reads the company, and which projects they see. B5 widens <see cref="AdminReach"/> with the rest.
/// </summary>
internal sealed class AdminDirectory(TcmsDbContext db, IPermissionEvaluator permissions) : IAdminDirectory
{
    private const string ReadCompany = "company:read";
    private const string ReadProject = "project:read";

    /// <remarks>
    /// <c>company:read</c> is asked at COMPANY scope, never as "held on any project": a PROJECT-scope Viewer grant
    /// carries it in the catalogue and must not answer it company-wide. One evaluation per project, as in the Java.
    /// </remarks>
    public async Task<AdminReach> ReachOfAsync(Guid userId, CancellationToken cancellationToken)
    {
        var readsCompany = (await permissions.EvaluateCompanyWideAsync(userId, cancellationToken)).Has(ReadCompany);
        var projects = await db.Set<ProjectEntity>()
            .AsNoTracking()
            .OrderBy(project => project.Name)
            .ThenBy(project => project.Id)
            .Select(project => project.Id)
            .ToListAsync(cancellationToken);

        var visible = new List<Guid>();
        foreach (var projectId in projects)
        {
            if ((await permissions.EvaluateAsync(userId, projectId, cancellationToken)).Has(ReadProject))
            {
                visible.Add(projectId);
            }
        }

        return new AdminReach(readsCompany, visible);
    }
}
