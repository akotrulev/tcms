using Tcms.Identity.Persistence;

namespace Tcms.Identity.Pending;

/// <summary>Plan 026 Q1's stand-in for B2's grant repository.</summary>
internal sealed class PendingRoleAssignmentRepository : IRoleAssignmentRepository
{
    public Task<IReadOnlyList<RoleAssignment>> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task DeleteAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");
}
