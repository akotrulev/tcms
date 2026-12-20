namespace Tcms.Identity.Persistence;

/// <summary>
/// The Java <c>RoleAssignment</c>'s four factories: a user or a team, on a project or on the whole company. Exactly one
/// subject, always (<c>ck_role_assignment_subject</c>); a company-wide grant is spelled as one at the call site.
/// </summary>
public sealed partial class RoleAssignment
{
    /// <summary>No project: the grant covers every project of the company, present and future.</summary>
    public bool IsCompanyScoped => ProjectId is null;

    /// <summary>A person's own Manager grant on one project: the kind a project must keep one of (plan 034).</summary>
    public bool IsPersonsManagerGrant => RoleId == Role.ManagerId && UserId is not null && ProjectId is not null;

    /// <summary>Promotes or demotes in place. Who and where are the grant's own and never move.</summary>
    public void ChangeRole(Guid roleId) => RoleId = roleId;

    public static RoleAssignment ForUserOnProject(
        Guid id, Guid companyId, Guid roleId, Guid userId, Guid projectId, Guid? grantedBy, DateTimeOffset now) =>
        Create(id, companyId, roleId, userId, null, RequireProject(projectId), grantedBy, now);

    public static RoleAssignment ForTeamOnProject(
        Guid id, Guid companyId, Guid roleId, Guid teamId, Guid projectId, Guid? grantedBy, DateTimeOffset now) =>
        Create(id, companyId, roleId, null, teamId, RequireProject(projectId), grantedBy, now);

    public static RoleAssignment ForUserOnCompany(
        Guid id, Guid companyId, Guid roleId, Guid userId, Guid? grantedBy, DateTimeOffset now) =>
        Create(id, companyId, roleId, userId, null, null, grantedBy, now);

    public static RoleAssignment ForTeamOnCompany(
        Guid id, Guid companyId, Guid roleId, Guid teamId, Guid? grantedBy, DateTimeOffset now) =>
        Create(id, companyId, roleId, null, teamId, null, grantedBy, now);

    private static RoleAssignment Create(
        Guid id, Guid companyId, Guid roleId, Guid? userId, Guid? teamId, Guid? projectId, Guid? grantedBy, DateTimeOffset now)
    {
        if ((userId is null) == (teamId is null))
        {
            throw new ArgumentException(
                "A role assignment names exactly one subject — a user or a team, never both and never neither "
                + "(ck_role_assignment_subject).");
        }

        return new RoleAssignment
        {
            Id = id,
            CompanyId = companyId,
            RoleId = roleId,
            UserId = userId,
            TeamId = teamId,
            ProjectId = projectId,
            GrantedBy = grantedBy,
            GrantedAt = now.UtcDateTime,
        };
    }

    private static Guid RequireProject(Guid projectId) =>
        projectId == Guid.Empty
            ? throw new ArgumentException(
                "A PROJECT-scope grant needs a project. For a company-wide grant use ForUserOnCompany or ForTeamOnCompany, "
                + "so the widening is explicit at the call site.",
                nameof(projectId))
            : projectId;
}
