package com.tcms.auth;

import java.time.Clock;
import java.util.UUID;
import org.springframework.boot.autoconfigure.condition.ConditionalOnWebApplication;
import org.springframework.stereotype.Component;

/**
 * One token bucket per API token — the arithmetic behind {@link RateLimitFilter}, kept apart from
 * it so that the part with a decision in it can be tested without a servlet, a container or a
 * database.
 *
 * <h2>The clock is the injected one</h2>
 *
 * <p>§60's rule ({@code ArchitectureRulesTest} enforces it): one time source, injected, never
 * {@code Instant.now()} at a call site. A monotonic source — {@code System.nanoTime} — is the
 * textbook choice for measuring an interval and is deliberately not used here: it cannot be
 * advanced from a test, so every assertion about refill would become a {@code Thread.sleep}, and a
 * suite that sleeps to prove a rate limit is a suite that is slow and flaky about the one property
 * this class has. What a wall clock costs in exchange is bounded and benign, and only in one
 * direction: a backwards step cannot hand anybody an allowance (see {@link GcraBucket}), and a forward
 * step refills a bucket early.
 *
 * <p>The bucket itself — and the map that holds one per token — are {@link GcraBucket} and
 * {@link KeyedBuckets}, shared with the unauthenticated limits since they arrived.
 */
@Component
// Non-web CLI runs have nothing to limit. Same condition as SecurityConfiguration, which is what
// puts the filter in front of this.
@ConditionalOnWebApplication(type = ConditionalOnWebApplication.Type.SERVLET)
class TokenRateLimiter {

    private final RateLimitProperties properties;
    private final Clock clock;
    private final KeyedBuckets<UUID> buckets;

    TokenRateLimiter(RateLimitProperties properties, Clock clock) {
        this.properties = properties;
        this.clock = clock;
        this.buckets = new KeyedBuckets<>("api_token", properties.burst(),
                properties.requestsPerMinute(), properties.maxTrackedTokens());
    }

    /** Whether this token may spend one request, and how long to wait if it may not. */
    RateDecision check(UUID tokenId) {
        if (!properties.enabled()) {
            return RateDecision.allow();
        }
        return buckets.spend(tokenId, nowMillis());
    }

    /**
     * <strong>{@code clock.millis()} throws on this application's clock bean.</strong> Not "is
     * imprecise" — throws, on every call, with {@code ArithmeticException: / by zero}.
     *
     * <p>{@code TcmsApplication.clock()} is {@code Clock.tick(systemUTC(), Duration.ofNanos(1000))},
     * the microsecond truncation §58 added so that an in-memory {@code Instant} equals the one
     * Postgres round-trips. {@code Clock.TickClock.millis()} computes
     * {@code floorMod(millis, tickNanos / 1_000_000)}, and a sub-millisecond tick makes that
     * divisor <strong>zero</strong>. So the JDK's own convenience method is a 500 on the request
     * path here, and it was unreachable until this class: nothing in the codebase had ever called
     * {@code millis()} on the injected clock, so a bean every module depends on carried a method
     * that could not be called and no gate could have said so.
     *
     * <p>{@link Clock#instant()} is unaffected — the truncation is applied there and is exactly
     * what it is for.
     */
    private long nowMillis() {
        return clock.instant().toEpochMilli();
    }

    /**
     * Visible for testing: how many tokens are currently being tracked. Idle ones are dropped at
     * the cap ({@link KeyedBuckets} says which and why); an unknown credential never authenticates,
     * so it never gets a bucket, and that is what bounds this map.
     */
    int trackedTokens() {
        return buckets.size();
    }
}
