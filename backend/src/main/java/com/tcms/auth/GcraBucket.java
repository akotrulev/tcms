package com.tcms.auth;

import java.time.Duration;

/**
 * One token bucket, held as <em>one timestamp</em> rather than as a running count of permits.
 * Extracted from {@link TokenRateLimiter} when the unauthenticated limits needed the same
 * arithmetic, so there is one implementation of it rather than two that could disagree.
 *
 * <h2>The first version counted, and it was wrong in a way its own test caught</h2>
 *
 * <p>The obvious implementation keeps a fractional {@code available} and adds
 * {@code elapsed × rate} to it on every request. It is also a floating-point accumulator: a
 * caller polling ten times a second earns ten increments of {@code 0.1}, whose sum is
 * {@code 0.9999999999999999}, so the permit it has waited exactly one second for does not
 * arrive — <strong>a caller that obeys {@code Retry-After} is refused again</strong>, which is
 * precisely the loop a limiter exists to interrupt, reached from the inside. The test named
 * {@code fractionsAccumulate} was written for the truncation bug in the same line and failed
 * on this one instead.
 *
 * <p>So the state is {@code nextFreeNanos} — the earliest instant at which the caller would be
 * <em>exactly</em> on its budget (GCRA's theoretical arrival time). One long, integer
 * arithmetic throughout, no accumulator to drift:
 *
 * <ul>
 *   <li>allowed while {@code nextFree - now} is within the burst tolerance, and each allowed
 *       request pushes {@code nextFree} out by one emission interval;</li>
 *   <li>refused otherwise, and the overshoot <em>is</em> the wait — no second formula that
 *       could disagree with the first;</li>
 *   <li>a bucket is full exactly when {@code nextFree <= now}, which is the same comparison
 *       rather than a second notion of idleness.</li>
 * </ul>
 *
 * <h2>Synchronized rather than lock-free</h2>
 *
 * <p>Read-modify-write over its one long, so a {@code synchronized} block is required for the count
 * to mean anything under concurrency. A CAS loop would be the same behaviour with a retry loop
 * bolted on.
 */
final class GcraBucket {

    private static final long NANOS_PER_MILLI = 1_000_000L;
    private static final long NANOS_PER_MINUTE = Duration.ofMinutes(1).toNanos();

    /** How long one request costs. Integer nanoseconds, so a rate of 7/min is expressible. */
    private final long intervalNanos;

    /**
     * How far ahead of {@code now} the budget may run — {@code (burst - 1)} intervals. A burst
     * of one is a strict one-at-a-time limiter, and the tolerance is correctly zero.
     */
    private final long burstToleranceNanos;

    private long nextFreeNanos = Long.MIN_VALUE;

    GcraBucket(int burst, int perMinute) {
        this.intervalNanos = NANOS_PER_MINUTE / perMinute;
        this.burstToleranceNanos = (burst - 1L) * intervalNanos;
    }

    synchronized RateDecision spend(long nowMillis) {
        long now = nowMillis * NANOS_PER_MILLI;
        // max(nextFree, now) is what makes an idle bucket refill to its capacity and NO
        // further: an hour of absence buys back the burst, not an hour of requests. It is also
        // what makes a clock that steps backwards harmless — the budget is not moved earlier.
        long budget = Math.max(nextFreeAt(now), now);

        if (budget - now <= burstToleranceNanos) {
            nextFreeNanos = budget + intervalNanos;
            return RateDecision.allow();
        }
        return RateDecision.refusedFor(Duration.ofNanos(budget - now - burstToleranceNanos));
    }

    /**
     * Gives back one spent permit — for a request that was let through this bucket and then
     * turned out not to be what the bucket counts (a sign-in that succeeded, against a ceiling on
     * <em>failed</em> sign-ins), or that a later limiter refused before anything ran.
     *
     * <p>Pulling {@code nextFree} below {@code now} is harmless: {@link #spend} reads
     * {@code max(nextFree, now)}, so a refund can fill the bucket and never overfill it.
     */
    synchronized void refund() {
        if (nextFreeNanos != Long.MIN_VALUE) {
            nextFreeNanos -= intervalNanos;
        }
    }

    synchronized boolean isFullAt(long nowMillis) {
        long now = nowMillis * NANOS_PER_MILLI;
        return nextFreeAt(now) <= now;
    }

    private long nextFreeAt(long now) {
        return nextFreeNanos == Long.MIN_VALUE ? now : nextFreeNanos;
    }
}
