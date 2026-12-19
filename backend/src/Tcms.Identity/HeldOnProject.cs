namespace Tcms.Identity;

/// <summary>One permission a person holds on one project through a grant naming it — the Java <c>RoleAssignmentRepository.HeldOnProject</c>.</summary>
internal sealed record HeldOnProject
{
    public Guid UserId { get; init; }

    public Guid ProjectId { get; init; }

    public string PermissionKey { get; init; } = string.Empty;
}
