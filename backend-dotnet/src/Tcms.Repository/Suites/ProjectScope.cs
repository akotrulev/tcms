using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Repository.Suites;

/// <summary>
/// The project gate for this module's services — the two halves of the Java <c>ProjectService.readVisible</c> and
/// <c>writeGranted</c> that <c>Tcms.Project</c> keeps internal: the project must exist in the caller's company (the named
/// filter and RLS), then the caller must hold <c>project:read</c> on it, asked through <see cref="IProjectAccess"/> so the
/// permission evaluator stays the only answer. Visibility is decided before any permission, so a caller who cannot see a
/// project cannot tell an absent id from an ungranted one by a 403.
/// </summary>
internal sealed class ProjectScope(TcmsDbContext db, IProjectAccess access)
{
    public enum Gate
    {
        /// <summary>Absent, another company's, or not visible: one bodiless 404 (§6t).</summary>
        Unreachable,

        /// <summary>Visible, and the permission is not held.</summary>
        Denied,

        Allowed,
    }

    public async Task<bool> IsVisibleAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<ProjectEntity>().AsNoTracking().AnyAsync(project => project.Id == projectId, cancellationToken)
        && await access.CanViewAsync(userId, projectId, cancellationToken);

    /// <summary>Every project of the caller's company they may see, by name — the cross-project search's reach. Possibly none.</summary>
    public async Task<IReadOnlyList<ProjectEntity>> VisibleProjectsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var candidates = await db.Set<ProjectEntity>().AsNoTracking()
            .OrderBy(project => project.Name).ThenBy(project => project.Id)
            .ToListAsync(cancellationToken);
        var visible = new List<ProjectEntity>(candidates.Count);
        foreach (var project in candidates)
        {
            if (await access.CanViewAsync(userId, project.Id, cancellationToken))
            {
                visible.Add(project);
            }
        }

        return visible;
    }

    /// <summary>The gate for a project-scoped write: reach first, then the key.</summary>
    public async Task<Gate> WriteGateAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken)
    {
        if (!await IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return Gate.Unreachable;
        }

        return await access.CanDoAsync(userId, projectId, permission, cancellationToken) ? Gate.Allowed : Gate.Denied;
    }

    /// <summary>Whether the caller holds <paramref name="permission"/> on a project already known reachable — for a key the row decides.</summary>
    public Task<bool> HoldsAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        access.CanDoAsync(userId, projectId, permission, cancellationToken);

    /// <summary>
    /// Whether the caller may use <paramref name="permission"/> on a row <paramref name="authorId"/> created: an <c>OWN</c>-qualified key
    /// answers differently for the author and for everybody else. The row decides, so this runs after the row is read.
    /// </summary>
    public Task<bool> HoldsOnAuthoredAsync(
        Guid userId, Guid projectId, string permission, Guid? authorId, CancellationToken cancellationToken) =>
        access.CanDoOnAuthoredAsync(userId, projectId, permission, authorId, cancellationToken);
}
