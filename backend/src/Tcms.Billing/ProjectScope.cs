using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Billing;

/// <summary>
/// This module's gate on the routes that name a project (plan 032 D10). It has two shapes, because money is company-wide: a budget
/// is written by someone who may hold no grant on the project at all, and a project-scoped gate would answer them 404.
/// </summary>
internal sealed class ProjectScope(TcmsDbContext db, IProjectAccess access)
{
    public enum Gate
    {
        /// <summary>Absent, another company's, or not visible: one bodiless 404.</summary>
        Unreachable,

        /// <summary>The permission is not held.</summary>
        Denied,

        Allowed,
    }

    /// <summary>The project must exist and be visible, and only then is the key asked.</summary>
    public async Task<Gate> GateAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken)
    {
        if (!await ExistsAsync(projectId, cancellationToken)
            || !await access.CanViewAsync(userId, projectId, cancellationToken))
        {
            return Gate.Unreachable;
        }

        return await access.CanDoAsync(userId, projectId, permission, cancellationToken) ? Gate.Allowed : Gate.Denied;
    }

    /// <summary>The company-wide key first, so a caller without it learns nothing about the id; then the project.</summary>
    public async Task<Gate> CompanyWideGateAsync(
        Guid userId, Guid projectId, string permission, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, permission, cancellationToken))
        {
            return Gate.Denied;
        }

        return await ExistsAsync(projectId, cancellationToken) ? Gate.Allowed : Gate.Unreachable;
    }

    private Task<bool> ExistsAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>().AnyAsync(project => project.Id == projectId, cancellationToken);
}
