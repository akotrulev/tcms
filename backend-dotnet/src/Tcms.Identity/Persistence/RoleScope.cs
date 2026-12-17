namespace Tcms.Identity.Persistence;

/// <summary>The values of <c>role.scope</c> — the Java <c>RoleScope</c>.</summary>
public static class RoleScope
{
    /// <summary>Granted in <c>instance_role_assignment</c>, never in <c>role_assignment</c>.</summary>
    public const string System = "SYSTEM";

    public const string Company = "COMPANY";

    public const string Project = "PROJECT";
}
