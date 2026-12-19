using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Reporting;

/// <summary>
/// This module's project gate (plan 031 D10): the Java <c>ProjectService</c>'s <c>readGranted</c> and <c>writeGranted</c>, which
/// make the same two checks. The project must exist in the caller's company and be visible to the caller before any permission is
/// consulted, so an unreachable project cannot be told from an absent one by a 403.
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
        if (!await db.Set<ProjectEntity>().AsNoTracking().AnyAsync(project => project.Id == projectId, cancellationToken)
            || !await access.CanViewAsync(userId, projectId, cancellationToken))
        {
            return Gate.Unreachable;
        }

        return await access.CanDoAsync(userId, projectId, permission, cancellationToken) ? Gate.Allowed : Gate.Denied;
    }
}
