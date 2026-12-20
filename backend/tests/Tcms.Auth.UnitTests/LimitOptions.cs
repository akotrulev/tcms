using Microsoft.Extensions.Options;
using Tcms.Auth.Limits;

namespace Tcms.Auth.UnitTests;

/// <summary>The limit settings the Java unit tests constructed, as options.</summary>
internal static class LimitOptions
{
    public static IOptions<RateLimitOptions> Of(
        bool enabled = true,
        int requestsPerMinute = 600,
        int burst = 120,
        int maxTrackedTokens = 10_000,
        UnauthenticatedLimitOptions? unauthenticated = null) =>
        Options.Create(new RateLimitOptions
        {
            Enabled = enabled,
            RequestsPerMinute = requestsPerMinute,
            Burst = burst,
            MaxTrackedTokens = maxTrackedTokens,
            SignInAttempts = 10,
            SignInLockout = TimeSpan.FromMinutes(15),
            Unauthenticated = unauthenticated ?? new UnauthenticatedLimitOptions(),
        });
}
