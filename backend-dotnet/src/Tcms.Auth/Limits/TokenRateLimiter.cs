using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tcms.Auth.Limits;

/// <summary>
/// One token bucket per API token (the Java <c>TokenRateLimiter</c>), kept apart from the middleware so the part with a
/// decision in it is tested without a host. The clock is the injected one: a monotonic source cannot be advanced from a
/// test, and a backwards step of the wall clock adds nothing (<see cref="GcraBucket"/>).
/// </summary>
internal sealed class TokenRateLimiter(IOptions<RateLimitOptions> options, TimeProvider time, ILogger<TokenRateLimiter> logger)
{
    private readonly RateLimitOptions limits = options.Value;

    private readonly KeyedBuckets<Guid> buckets = new(
        "api_token", options.Value.Burst, options.Value.RequestsPerMinute, options.Value.MaxTrackedTokens, logger);

    /// <summary>How many tokens are tracked: an unknown credential never authenticates, so never gets a bucket.</summary>
    public int TrackedTokens => buckets.Count;

    /// <summary>Whether this token may spend one request, and how long to wait if not.</summary>
    public RateDecision Check(Guid tokenId) =>
        limits.Enabled ? buckets.Spend(tokenId, time.GetUtcNow().ToUnixTimeMilliseconds()) : RateDecision.Allow;
}
