namespace Tcms.Identity;

/// <summary>
/// A grant naming a project, as the role name it renders — the Java <c>RoleAssignmentRepository.ProjectRoleName</c>.
/// <see cref="Via"/> is <c>DIRECT</c> or <c>TEAM</c>; <see cref="TeamId"/> is set for the second.
/// </summary>
internal sealed record ProjectRoleName
{
    public Guid UserId { get; init; }

    public Guid ProjectId { get; init; }

    public string RoleName { get; init; } = string.Empty;

    /// <summary>How many permissions the role carries: its strength, when two grants name one project.</summary>
    public long PermissionCount { get; init; }

    public string Via { get; init; } = string.Empty;

    public Guid? TeamId { get; init; }
}
