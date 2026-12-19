namespace Tcms.Identity;

/// <summary>
/// Which rows a held permission covers (roles spec §A5) — the Java <c>PermissionQualifier</c>, in its order.
/// <see cref="None"/> is "not held"; a held permission is never qualified to it.
/// </summary>
public enum PermissionQualifier
{
    None,
    Own,
    PlanScope,
    All,
}
