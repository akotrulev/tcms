namespace Tcms.Auth.Limits;

/// <summary>
/// One token bucket held as <em>one timestamp</em> — GCRA's theoretical arrival time — rather than a running count (the
/// Java <c>GcraBucket</c>). A fractional accumulator drifts (ten increments of 0.1 are not 1.0), and a caller that obeys
/// <c>Retry-After</c> is refused again; integer nanoseconds cannot drift, and the overshoot <em>is</em> the wait.
/// </summary>
/// <remarks>
/// Allowed while <c>nextFree − now</c> is within the burst tolerance, each allowed request pushing <c>nextFree</c> out by
/// one interval; <c>max(nextFree, now)</c> refills an idle bucket to capacity and no further, and makes a clock stepping
/// backwards harmless. Locked rather than lock-free: a read-modify-write over one long.
/// </remarks>
internal sealed class GcraBucket
{
    private const long NanosPerMilli = 1_000_000L;
    private const long NanosPerMinute = 60_000_000_000L;

    private readonly long intervalNanos;
    private readonly long burstToleranceNanos;
    private readonly Lock gate = new();
    private long nextFreeNanos = long.MinValue;

    public GcraBucket(int burst, int perMinute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(burst, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(perMinute, 1);
        intervalNanos = NanosPerMinute / perMinute;
        burstToleranceNanos = (burst - 1L) * intervalNanos;
    }

    public RateDecision Spend(long nowMillis)
    {
        var now = nowMillis * NanosPerMilli;
        lock (gate)
        {
            var budget = Math.Max(NextFreeAt(now), now);
            if (budget - now <= burstToleranceNanos)
            {
                nextFreeNanos = budget + intervalNanos;
                return RateDecision.Allow;
            }

            return RateDecision.RefusedFor(FromNanos(budget - now - burstToleranceNanos));
        }
    }

    /// <summary>
    /// Gives back one spent permit — for a request this bucket let through that turned out not to be what it counts, or
    /// that a later limiter refused. Pulling the budget below now cannot overfill: <see cref="Spend"/> reads the max.
    /// </summary>
    public void Refund()
    {
        lock (gate)
        {
            if (nextFreeNanos != long.MinValue)
            {
                nextFreeNanos -= intervalNanos;
            }
        }
    }

    /// <summary>Full: indistinguishable from a bucket never used, so forgetting it changes no answer.</summary>
    public bool IsFullAt(long nowMillis)
    {
        var now = nowMillis * NanosPerMilli;
        lock (gate)
        {
            return NextFreeAt(now) <= now;
        }
    }

    private long NextFreeAt(long now) => nextFreeNanos == long.MinValue ? now : nextFreeNanos;

    private static TimeSpan FromNanos(long nanos) => TimeSpan.FromTicks(nanos / 100);
}
