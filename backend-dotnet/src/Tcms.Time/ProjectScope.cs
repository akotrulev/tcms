using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Time;

/// <summary>
/// This module's project gate (plan 032 D10), and the Java <c>TimeAccess</c>. <c>time:log</c>, <c>time:read</c> and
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

    /// <summary>The projects the caller can see and holds <paramref name="permission"/> on, as id to name.</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> GrantingAsync(
        Guid userId, string permission, CancellationToken cancellationToken)
    {
        var granting = new Dictionary<Guid, string>();
        foreach (var project in await ProjectsAsync(cancellationToken))
        {
            if (await GrantsAsync(userId, project.Id, permission, cancellationToken))
            {
                granting.Add(project.Id, project.Name);
            }
        }

        return granting;
    }

    public async Task<bool> HoldsAnywhereAsync(Guid userId, string permission, CancellationToken cancellationToken)
    {
        foreach (var project in await ProjectsAsync(cancellationToken))
        {
            if (await GrantsAsync(userId, project.Id, permission, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<bool> GrantsAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        await access.CanViewAsync(userId, projectId, cancellationToken)
        && await access.CanDoAsync(userId, projectId, permission, cancellationToken);

    private Task<List<NamedProject>> ProjectsAsync(CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>()
            .OrderBy(project => project.Name).ThenBy(project => project.Id)
            .Select(project => new NamedProject(project.Id, project.Name))
            .ToListAsync(cancellationToken);

    private sealed record NamedProject(Guid Id, string Name);
}
