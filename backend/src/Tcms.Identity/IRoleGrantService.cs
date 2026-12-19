using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>Granting a role. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IRoleGrantService
{
    Task<RoleGrant> GrantAsync(Guid callerId, RoleAssignmentInput input, CancellationToken cancellationToken);
}
