namespace Tcms.Identity;

/// <summary>One COMPANY-scope role a person holds, directly or through a team — the Java <c>RoleAssignmentRepository.CompanyRoleName</c>.</summary>
internal sealed record CompanyRoleName
{
    public Guid UserId { get; init; }

    public Guid RoleId { get; init; }

    public string RoleName { get; init; } = string.Empty;
}
