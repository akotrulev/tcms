using WireRoleAssignment = Tcms.Http.Contract.RoleAssignment;

namespace Tcms.Identity;

/// <summary>What a grant came to — the Java <c>RoleGrantService.Grant</c>.</summary>
public abstract record RoleGrant
{
    private RoleGrant()
    {
    }

    /// <summary>The project named is not in this company — the same answer for absent and another company's (§6t).</summary>
    public sealed record NotFound : RoleGrant;

    public sealed record Forbidden : RoleGrant;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RoleGrant;

    /// <summary>The person or team already holds a different role on this project (plan 034): one direct grant each.</summary>
    public sealed record AlreadyOnProject(string RoleName) : RoleGrant;

    /// <summary>The identical grant already existed — 200, not 409: the caller's intent is already true.</summary>
    public sealed record Existing(WireRoleAssignment View) : RoleGrant;

    public sealed record Created(WireRoleAssignment View) : RoleGrant;
}
