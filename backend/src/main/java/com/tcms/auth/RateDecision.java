package com.tcms.auth;

import java.time.Duration;

/**
 * Whether one request may proceed, and how long to wait if it may not — the answer every limiter in
 * this package gives, so that every 429 it produces is computed and rounded the same way.
 *
 * @param retryAfter the wait a refused caller is told about, and {@code null} when allowed.
 *                   <strong>Rounded up, and never below one second</strong>: rounding down
 *                   produces the case where a client that obeys the header exactly is refused
 *                   again through no fault of its own, and a {@code Retry-After: 0} is an
 *                   instruction to retry immediately, which is the loop.
 */
record RateDecision(boolean allowed, Duration retryAfter) {

    static RateDecision allow() {
        return new RateDecision(true, null);
    }

    static RateDecision refusedFor(Duration wait) {
        Duration atLeastASecond = wait.compareTo(Duration.ofSeconds(1)) < 0
                ? Duration.ofSeconds(1)
                : Duration.ofSeconds(ceilToSeconds(wait));
        return new RateDecision(false, atLeastASecond);
    }

    private static long ceilToSeconds(Duration wait) {
        return (wait.toMillis() + 999) / 1000;
    }
}
