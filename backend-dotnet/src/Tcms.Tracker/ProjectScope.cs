using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker;

/// <summary>
/// This module's project gate (plan 030 D10) — the halves of the Java <c>ProjectService</c>'s <c>readVisible</c>,
/// <c>readAllVisible</c> and <c>writeGranted</c> that <c>Tcms.Project</c> keeps internal: the project must exist in the caller's
/// company (the named filter and RLS), then the caller must hold <c>project:read</c> on it. Visibility is decided before any
/// permission, so a caller who cannot see a project cannot tell an absent id from an ungranted one by a 403.
/// </summary>
internal sealed class ProjectScope(TcmsDbContext db, IProjectAccess access)
{
    /// <summary>The project, when the caller may see it; null for absent, another company's and ungranted alike (§6t).</summary>
    public async Task<ProjectEntity?> VisibleAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<ProjectEntity>().AsNoTracking().SingleOrDefaultAsync(project => project.Id == projectId, cancellationToken)
            is { } project && await access.CanViewAsync(userId, project.Id, cancellationToken)
            ? project
            : null;

    /// <summary>Every project of the caller's company they may see, by name. Possibly none.</summary>
    public async Task<IReadOnlyList<ProjectEntity>> AllVisibleAsync(Guid userId, CancellationToken cancellationToken)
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
    public async Task<TrackerGate<ProjectEntity>> GateAsync(
        Guid userId, Guid projectId, string permission, CancellationToken cancellationToken)
    {
        if (await VisibleAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return new TrackerGate<ProjectEntity>.Unreachable();
        }

        return await access.CanDoAsync(userId, projectId, permission, cancellationToken)
            ? new TrackerGate<ProjectEntity>.Allowed(project)
            : new TrackerGate<ProjectEntity>.Denied();
    }

    /// <summary><see cref="GateAsync"/>, with <paramref name="work"/> run only for a caller it allows.</summary>
    public async Task<TrackerGate<T>> GatedAsync<T>(
        Guid userId, Guid projectId, string permission, Func<ProjectEntity, Task<T>> work, CancellationToken cancellationToken) =>
        await GateAsync(userId, projectId, permission, cancellationToken) switch
        {
            TrackerGate<ProjectEntity>.Allowed allowed => new TrackerGate<T>.Allowed(await work(allowed.Value)),
            TrackerGate<ProjectEntity>.Denied => new TrackerGate<T>.Denied(),
            _ => new TrackerGate<T>.Unreachable(),
        };
}
