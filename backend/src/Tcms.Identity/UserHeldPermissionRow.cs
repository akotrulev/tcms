namespace Tcms.Identity;

/// <summary>A <c>role_permission</c> row one user reaches without naming a project, with the scope of the granting role.</summary>
internal sealed record UserHeldPermissionRow
{
    public Guid UserId { get; init; }

    /// <summary><c>SYSTEM</c>, <c>COMPANY</c> or <c>PROJECT</c>.</summary>
    public string Scope { get; init; } = string.Empty;

    public string PermissionKey { get; init; } = string.Empty;

    public string Qualifier { get; init; } = string.Empty;

    public HeldPermissionRow Held() => new() { PermissionKey = PermissionKey, Qualifier = Qualifier };
}
