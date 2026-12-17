namespace Tcms.Identity;

/// <summary>One <c>role_permission</c> row a term reaches — the Java <c>HeldPermissionRow</c> projection.</summary>
internal sealed record HeldPermissionRow
{
    public string PermissionKey { get; init; } = string.Empty;

    /// <summary>As stored: <c>ALL</c>, <c>OWN</c> or <c>PLAN_SCOPE</c> (<see cref="PermissionQualifiers.OfStored"/>).</summary>
    public string Qualifier { get; init; } = string.Empty;
}
