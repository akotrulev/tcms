namespace Tcms.Identity;

/// <summary>What a revoke came to — the Java <c>RoleGrantService.Revoke</c>, with its <c>SelfLockout</c> as a value.</summary>
internal abstract record RoleRevocation
{
    private RoleRevocation()
    {
    }

    /// <summary>Revoked, or not there to revoke (absent and another company's are one answer).</summary>
    public sealed record Revoked : RoleRevocation;

    public sealed record Forbidden : RoleRevocation;

    /// <summary>The grant's project is not in this company.</summary>
    public sealed record NotFound : RoleRevocation;

    /// <summary>The revoke would have taken away the caller's own ability to revoke here; rolled back, delete and audit both.</summary>
    public sealed record SelfLockout : RoleRevocation;

    /// <summary>The revoke would leave the project with no Manager; <paramref name="Name"/> is its only one.</summary>
    public sealed record LastManager(string Name) : RoleRevocation;
}
