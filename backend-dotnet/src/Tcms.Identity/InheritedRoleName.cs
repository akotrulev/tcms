namespace Tcms.Identity;

/// <summary>
/// A company-wide grant of a PROJECT-scope role, which every project inherits unless a grant names it — the Java
/// <c>RoleAssignmentRepository.InheritedRoleName</c>.
/// </summary>
internal sealed record InheritedRoleName
{
    public Guid UserId { get; init; }

    public string RoleName { get; init; } = string.Empty;

    public long PermissionCount { get; init; }
}
