using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Work;

/// <summary>
/// This module's project gate (plan 030 D10) — the halves of the Java <c>ProjectService</c>'s <c>readVisible</c> and
/// <c>readAllVisible</c> that <c>Tcms.Project</c> keeps internal: the project must exist in the caller's company (the named
/// filter and RLS), then the caller must hold <c>project:read</c> on it.
/// </summary>
internal sealed class ProjectScope(TcmsDbContext db, IProjectAccess access)
{
    /// <summary>The project, when the caller may see it; null for absent, another company's and ungranted alike (§6t).</summary>
    public async Task<ProjectEntity?> VisibleAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<ProjectEntity>().AsNoTracking().SingleOrDefaultAsync(project => project.Id == projectId, cancellationToken)
            is { } project && await access.CanViewAsync(userId, project.Id, cancellationToken)
            ? project
            : null;

    /// <summary>
    /// The projects Home reads (spec 049): those they may see that are not archived, narrowed to <paramref name="projectId"/>
    /// when one is named. Null when the named project is none of them.
    /// </summary>
    public async Task<IReadOnlyList<ProjectEntity>?> CurrentAsync(
        Guid userId, Guid? projectId, CancellationToken cancellationToken)
    {
        if (projectId is not { } named)
        {
            return (await AllVisibleAsync(userId, cancellationToken)).Where(project => project.ArchivedAt is null).ToList();
        }

        return await VisibleAsync(userId, named, cancellationToken) is { ArchivedAt: null } project ? [project] : null;
    }

    /// <summary>Every project of the caller's company they may see. Possibly none.</summary>
    public async Task<IReadOnlyList<ProjectEntity>> AllVisibleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var candidates = await db.Set<ProjectEntity>().AsNoTracking().ToListAsync(cancellationToken);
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
}
