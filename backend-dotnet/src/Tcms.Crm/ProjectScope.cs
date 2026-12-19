using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Crm;

/// <summary>
/// This module's project gate (plan 032 D10), as <c>Tcms.Documentation</c>'s: <c>Tcms.Project</c> keeps its own internal. The project
/// must exist in the caller's company and the caller must hold <c>project:read</c> on it, and only then is the key asked.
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

    public async Task<Gate> GateAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken)
    {
        if (!await db.Set<ProjectEntity>().AnyAsync(project => project.Id == projectId, cancellationToken)
            || !await access.CanViewAsync(userId, projectId, cancellationToken))
        {
            return Gate.Unreachable;
        }

        return await access.CanDoAsync(userId, projectId, permission, cancellationToken) ? Gate.Allowed : Gate.Denied;
    }
}
