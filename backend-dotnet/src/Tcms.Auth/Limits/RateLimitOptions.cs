namespace Tcms.Auth.Limits;

/// <summary>
/// <c>Tcms:RateLimit</c> — the Java <c>RateLimitProperties</c> (<c>tcms.rate-limit</c>), key for key, with its
/// <c>unauthenticated</c> half nested (<see cref="Unauthenticated"/>). The defaults are the Java <c>application.yml</c>'s.
/// </summary>
/// <remarks>
/// The counters are in memory, in one process: a second replica multiplies every bound by the replica count, and a
/// restart forgets every lock — the price of not writing to Postgres on every request it protects.
/// </remarks>
public sealed class RateLimitOptions
{
    public const string SectionName = "Tcms:RateLimit";

    /// <summary>Whether anything is counted. Off is no bound at all; it exists for debugging a refusal.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The sustained rate one API token is refilled at — a bound on an accident, not a quota.</summary>
    public int RequestsPerMinute { get; set; } = 600;

    /// <summary>How many requests one API token may spend at once.</summary>
    public int Burst { get; set; } = 120;

    /// <summary>The soft cap on the per-token bucket map.</summary>
    public int MaxTrackedTokens { get; set; } = 10_000;

    /// <summary>Sign-in attempts one real client address may make inside <see cref="SignInLockout"/>.</summary>
    public int SignInAttempts { get; set; } = 10;

    /// <summary>How long the address count lives, and the first lock the address serves.</summary>
    public TimeSpan SignInLockout { get; set; } = TimeSpan.FromMinutes(15);

    public UnauthenticatedLimitOptions Unauthenticated { get; set; } = new();
}
