using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Documentation;

/// <summary>
/// This module's project gate (plan 029 D10) — the halves of the Java <c>ProjectService</c>'s <c>readVisible</c>, <c>readGranted</c> and
/// <c>writeGranted</c> that <c>Tcms.Project</c> keeps internal: the project must exist in the caller's company (the named filter and
/// RLS), then the caller must hold <c>project:read</c> on it. Visibility is decided before any permission, so a caller who cannot see
/// a project cannot tell an absent id from an ungranted one by a 403.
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

    /// <summary>The gate for a project-scoped write, or a read that costs a key: reach first, then the key.</summary>
    public async Task<Gate> GateAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken)
    {
        if (!await IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return Gate.Unreachable;
        }

        return await access.CanDoAsync(userId, projectId, permission, cancellationToken) ? Gate.Allowed : Gate.Denied;
    }

    /// <summary>A <c>PLAN_SCOPE</c>-qualified key, decided by whether the row is plan-scoped: asked after <see cref="GateAsync"/>.</summary>
    public Task<bool> HoldsOnScopeAsync(
        Guid userId, Guid projectId, string permission, bool rowIsPlanScoped, CancellationToken cancellationToken) =>
        access.CanDoOnScopeAsync(userId, projectId, permission, rowIsPlanScoped, cancellationToken);
}
