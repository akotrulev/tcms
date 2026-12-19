namespace Tcms.Identity;

/// <summary>What a revoke came to — the Java <c>RoleGrantService.Revoke</c>, with its <c>SelfLockout</c> as a value.</summary>
internal enum RoleRevocation
{
    /// <summary>Revoked, or not there to revoke (absent and another company's are one answer).</summary>
    Revoked,

    Forbidden,

    /// <summary>The grant's project is not in this company.</summary>
    NotFound,

    /// <summary>The revoke would have taken away the caller's own ability to revoke here; rolled back, delete and audit both.</summary>
    SelfLockout,
}
