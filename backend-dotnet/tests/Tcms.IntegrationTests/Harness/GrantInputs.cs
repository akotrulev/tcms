using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Builds <c>POST /role-assignments</c> bodies for one subject, so a test names the subject kind rather than
/// filling the contract's four-argument constructor (<c>projectId, roleId, teamId, userId</c>) in the right order.
/// A null <c>projectId</c> asks for a company-wide grant.
/// </summary>
public static class GrantInputs
{
    public static RoleAssignmentInput ToUser(Guid roleId, Guid userId, Guid? projectId) => new(projectId, roleId, null, userId);

    public static RoleAssignmentInput ToTeam(Guid roleId, Guid teamId, Guid? projectId) => new(projectId, roleId, teamId, null);
}
