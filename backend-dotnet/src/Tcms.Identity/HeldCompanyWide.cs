namespace Tcms.Identity;

/// <summary>
/// One permission a person holds through a company-wide grant — the Java <c>RoleAssignmentRepository.HeldCompanyWide</c>.
/// <see cref="RoleScope"/> separates a COMPANY role (held everywhere) from an inherited PROJECT role (replaced on a project
/// a grant names).
/// </summary>
internal sealed record HeldCompanyWide
{
    public Guid UserId { get; init; }

    public string RoleScope { get; init; } = string.Empty;

    public string PermissionKey { get; init; } = string.Empty;
}
