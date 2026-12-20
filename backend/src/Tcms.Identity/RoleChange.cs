using WireRoleAssignment = Tcms.Http.Contract.RoleAssignment;

namespace Tcms.Identity;

/// <summary>What a change of a grant's role came to (plan 034).</summary>
internal abstract record RoleChange
{
    private RoleChange()
    {
    }

    /// <summary>No such grant here, or its project is not in this company.</summary>
    public sealed record NotFound : RoleChange;

    public sealed record Forbidden : RoleChange;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RoleChange;

    /// <summary>The change would leave the project with no Manager; <paramref name="Name"/> is its only one.</summary>
    public sealed record LastManager(string Name) : RoleChange;

    /// <summary>The grant as it now stands, whether or not the role was already the one asked for.</summary>
    public sealed record Changed(WireRoleAssignment View) : RoleChange;
}
