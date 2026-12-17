namespace Tcms.Identity;

/// <summary>One <c>role_permission</c> row: a key one role confers.</summary>
internal sealed record RolePermissionRow
{
    public Guid RoleId { get; init; }

    public string PermissionKey { get; init; } = string.Empty;
}
