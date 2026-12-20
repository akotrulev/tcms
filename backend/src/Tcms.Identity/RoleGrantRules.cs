using PersistedRole = Tcms.Identity.Persistence.Role;
using PersistedRoleAssignment = Tcms.Identity.Persistence.RoleAssignment;
using PersistedRoleScope = Tcms.Identity.Persistence.RoleScope;

namespace Tcms.Identity;

/// <summary>What a grant may carry (plan 034): the refusals that need no database, each a sentence on <c>roleId</c>.</summary>
internal static class RoleGrantRules
{
    public const string ChooseARole = "Choose a role.";

    public const string ChooseAProjectRole = "Choose Manager or Member.";

    public const string CompanyWideKeepsItsRole = "A company-wide grant keeps its role. Remove it and grant another.";

    public const string ManagerIsOnePersonOnOneProject = "Manager is for one person on one project. Choose Member instead.";

    /// <summary>Manager is for people on one project only: never a team, never company-wide.</summary>
    public static string? ManagerError(Guid roleId, Guid? teamId, Guid? projectId) =>
        roleId == PersistedRole.ManagerId && (teamId is not null || projectId is null) ? ManagerIsOnePersonOnOneProject : null;

    /// <summary>Why <paramref name="grant"/> cannot be changed to the role, or null when it can.</summary>
    /// <param name="roleId">The role asked for.</param>
    /// <param name="assignableScope">That role's scope, or null when there is no such role or it is not one to grant.</param>
    /// <param name="grant">The grant as it stands.</param>
    public static string? ChangeError(Guid roleId, string? assignableScope, PersistedRoleAssignment grant)
    {
        ArgumentNullException.ThrowIfNull(grant);
        if (assignableScope is null)
        {
            return ChooseARole;
        }

        if (assignableScope != PersistedRoleScope.Project)
        {
            return ChooseAProjectRole;
        }

        return grant.ProjectId is null ? CompanyWideKeepsItsRole : ManagerError(roleId, grant.TeamId, grant.ProjectId);
    }
}
