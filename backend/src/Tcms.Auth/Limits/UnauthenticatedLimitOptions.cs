namespace Tcms.Auth.Limits;

/// <summary>
/// <c>Tcms:RateLimit:Unauthenticated</c> — the bounds on a caller with no credential (the Java
/// <c>UnauthenticatedLimitProperties</c>), switched with the rest by <see cref="RateLimitOptions.Enabled"/>.
/// </summary>
public sealed class UnauthenticatedLimitOptions
{
    /// <summary>Sign-in attempts one account (the address as typed) may take inside <see cref="AccountWindow"/>.</summary>
    public int AccountAttempts { get; set; } = 5;

    /// <summary>How long that count lives, from its first attempt.</summary>
    public TimeSpan AccountWindow { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>The first account lock; each further one doubles.</summary>
    public TimeSpan AccountLockout { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>The cap on any lock, and the quiet period after which a key's lock history is forgiven.</summary>
    public TimeSpan MaxLockout { get; set; } = TimeSpan.FromHours(24);

    /// <summary>The global ceiling on failed sign-ins across every account.</summary>
    public int FailedSignInsPerMinute { get; set; } = 20;

    public int FailedSignInBurst { get; set; } = 20;

    /// <summary>The global rate for every other unauthenticated <c>/auth</c> route together.</summary>
    public int RouteRequestsPerMinute { get; set; } = 120;

    public int RouteBurst { get; set; } = 60;

    /// <summary>The rate for any one invitation token or OAuth <c>state</c>.</summary>
    public int TokenRequestsPerMinute { get; set; } = 10;

    public int TokenBurst { get; set; } = 5;

    /// <summary>The per-client-address rate on those routes, applied only to a real address.</summary>
    public int AddressRequestsPerMinute { get; set; } = 60;

    public int AddressBurst { get; set; } = 30;

    /// <summary>The soft cap on each in-memory map.</summary>
    public int MaxTrackedKeys { get; set; } = 10_000;
}
