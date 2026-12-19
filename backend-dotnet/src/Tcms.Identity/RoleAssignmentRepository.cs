using Microsoft.EntityFrameworkCore;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// The Java <c>RoleAssignmentRepository</c>'s entity reads and writes, in the scope's company. Its native queries are
/// <see cref="RoleAssignmentQueries"/>.
/// </summary>
internal sealed class RoleAssignmentRepository(TcmsDbContext db) : IRoleAssignmentRepository
{
    public async Task<IReadOnlyList<RoleAssignment>> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Set<RoleAssignment>()
            .AsNoTracking()
            .Where(grant => grant.UserId == userId)
            .OrderBy(grant => grant.GrantedAt)
            .ThenBy(grant => grant.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<HeldProjectRole>> ProjectRolesHeldByAsync(
        Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var named = await db.ProjectRoleNamesAsync(companyId, userIds, cancellationToken);
        var inherited = await db.InheritedRoleNamesAsync(companyId, userIds, cancellationToken);
        return
        [
            .. named.Select(grant => new HeldProjectRole(grant.UserId, grant.ProjectId, grant.RoleName)),
            .. inherited.Select(grant => new HeldProjectRole(grant.UserId, null, grant.RoleName)),
        ];
    }

    /// <summary>A grant of another company, or none, deletes nothing: under the filter and RLS the two are one answer.</summary>
    public Task DeleteAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        db.Set<RoleAssignment>().Where(grant => grant.Id == assignmentId).ExecuteDeleteAsync(cancellationToken);
}
