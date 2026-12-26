namespace Tcms.Identity;

/// <summary>
/// One row of a grant naming a project that reaches a user. The key and qualifier are null for a role that confers nothing:
/// the grant is still there.
/// </summary>
internal sealed record ProjectHeldPermissionRow
{
    public Guid UserId { get; init; }

    public Guid ProjectId { get; init; }

    public string? PermissionKey { get; init; }

    public string? Qualifier { get; init; }

    public IEnumerable<HeldPermissionRow> Held() =>
        PermissionKey is { } key && Qualifier is { } qualifier
            ? [new HeldPermissionRow { PermissionKey = key, Qualifier = qualifier }]
            : [];
}
