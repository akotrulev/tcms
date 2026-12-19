namespace Tcms.Auth.Limits;

/// <summary>
/// Whether one request may proceed, and how long to wait if not — every limiter's answer, so every 429 is computed and
/// rounded the same way (the Java <c>RateDecision</c>).
/// </summary>
/// <param name="RetryAfter">The wait a refused caller is told; null when allowed. <strong>Rounded up and never below one
/// second</strong>: rounding down refuses a client that obeys the header exactly, and <c>Retry-After: 0</c> is the loop.</param>
internal readonly record struct RateDecision(bool Allowed, TimeSpan? RetryAfter)
{
    public static RateDecision Allow { get; } = new(true, null);

    public static RateDecision RefusedFor(TimeSpan wait)
    {
        var millis = wait.Ticks / TimeSpan.TicksPerMillisecond;
        var seconds = wait < TimeSpan.FromSeconds(1) ? 1 : (millis + 999) / 1000;
        return new RateDecision(false, TimeSpan.FromSeconds(seconds));
    }

    /// <summary>The refusal's wait in whole seconds, for the header and the prose.</summary>
    public long RetryAfterSeconds => (long)(RetryAfter ?? TimeSpan.Zero).TotalSeconds;
}
