using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Time;

/// <summary>
/// This module's project gate (plan 032 D10), and the Java <c>TimeAccess</c>. <c>time:log</c> and
/// <c>time:approve</c> are project grants while a period is per person and spans projects (016 D-i), so half the surface has no
/// project to gate against: there a caller needs the key on at least one project they can see. Every answer comes from
/// <see cref="IProjectAccess"/>.
/// </summary>
internal sealed class ProjectScope(TcmsDbContext db, IProjectAccess access)
{
    public enum Gate
    {
        /// <summary>Absent, another company's, or not visible: one bodiless 404.</summary>
        Unreachable,

        /// <summary>Visible, and the permission is not held.</summary>
        Denied,

        Allowed,
    }

    public async Task<Gate> GateAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken)
    {
        if (!await db.Set<ProjectEntity>().AnyAsync(project => project.Id == projectId, cancellationToken)
            || !await access.CanViewAsync(userId, projectId, cancellationToken))
        {
            return Gate.Unreachable;
        }

        return await access.CanDoAsync(userId, projectId, permission, cancellationToken) ? Gate.Allowed : Gate.Denied;
    }

    /// <summary>Those of <paramref name="projectIds"/> the caller can see.</summary>
    public Task<IReadOnlySet<Guid>> VisibleAmongAsync(
        Guid userId, IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken) =>
        access.ProjectsWhereCanDoAsync(userId, projectIds, IProjectAccess.ViewProject, cancellationToken);

    /// <summary>The projects the caller can see and holds <paramref name="permission"/> on, as id to name.</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> GrantingAsync(
        Guid userId, string permission, CancellationToken cancellationToken)
    {
        var projects = await ProjectsAsync(cancellationToken);
        var visible = await VisibleAmongAsync(userId, [.. projects.Select(project => project.Id)], cancellationToken);
        var granted = await access.ProjectsWhereCanDoAsync(userId, visible, permission, cancellationToken);
        return projects.Where(project => granted.Contains(project.Id)).ToDictionary(project => project.Id, project => project.Name);
    }

    public async Task<bool> HoldsAnywhereAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        (await GrantingAsync(userId, permission, cancellationToken)).Count > 0;

    private Task<List<NamedProject>> ProjectsAsync(CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>()
            .OrderBy(project => project.Name).ThenBy(project => project.Id)
            .Select(project => new NamedProject(project.Id, project.Name))
            .ToListAsync(cancellationToken);

    private sealed record NamedProject(Guid Id, string Name);
}
