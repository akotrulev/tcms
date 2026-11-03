package com.tcms.auth;

import java.time.Duration;
import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.validation.annotation.Validated;

/**
 * The bounds on what a caller with no credential may do — the half of {@code tcms.rate-limit} that
 * did not exist while the instance was tailnet-only, and became the only gate once Funnel served it
 * to the internet.
 *
 * <p>Switched on and off with the rest of {@code tcms.rate-limit} by
 * {@link RateLimitProperties#enabled()}; the per-address sign-in lockout keeps its original keys
 * there ({@code sign-in-attempts}, {@code sign-in-lockout}) and borrows {@link #maxLockout} from
 * here.
 *
 * @param accountAttempts        sign-in attempts one account may take inside
 *                               {@code accountWindow} before it is locked
 * @param accountWindow          how long that count lives, from its first attempt
 * @param accountLockout         the first lock; each further one doubles
 * @param maxLockout             the cap on any lock, account or address — and the quiet period
 *                               after which a key's lock history is forgiven
 * @param failedSignInsPerMinute the GLOBAL ceiling on failed sign-ins, across every account; past
 *                               it every sign-in waits, which is what stops a credential-stuffing
 *                               run that spreads itself thin across accounts
 * @param failedSignInBurst      how many failures may arrive at once before the ceiling bites
 * @param routeRequestsPerMinute the global rate for every other unauthenticated {@code /auth}
 *                               route together (invitations, SSO and social legs, LDAP)
 * @param routeBurst             its burst
 * @param tokenRequestsPerMinute the rate for any one invitation token or OAuth {@code state}
 * @param tokenBurst             its burst
 * @param addressRequestsPerMinute the per-client-address rate on those routes, applied only when
 *                               the address is a real one (see {@link ClientAddress})
 * @param addressBurst           its burst
 * @param maxTrackedKeys         the soft cap on each in-memory map
 */
@ConfigurationProperties(prefix = "tcms.rate-limit.unauthenticated")
@Validated
public record UnauthenticatedLimitProperties(
        int accountAttempts,
        Duration accountWindow,
        Duration accountLockout,
        Duration maxLockout,
        int failedSignInsPerMinute,
        int failedSignInBurst,
        int routeRequestsPerMinute,
        int routeBurst,
        int tokenRequestsPerMinute,
        int tokenBurst,
        int addressRequestsPerMinute,
        int addressBurst,
        int maxTrackedKeys) {

    /** Compact constructor, for {@link RateLimitProperties}' reason: one mechanism, all checks. */
    public UnauthenticatedLimitProperties {
        atLeastOne("account-attempts", accountAttempts);
        positive("account-window", accountWindow);
        positive("account-lockout", accountLockout);
        positive("max-lockout", maxLockout);
        if (accountLockout.compareTo(maxLockout) > 0) {
            throw new IllegalArgumentException("tcms.rate-limit.unauthenticated.account-lockout ("
                    + accountLockout + ") must not exceed max-lockout (" + maxLockout + ")");
        }
        bucket("failed-sign-ins-per-minute", failedSignInsPerMinute, failedSignInBurst);
        bucket("route-requests-per-minute", routeRequestsPerMinute, routeBurst);
        bucket("token-requests-per-minute", tokenRequestsPerMinute, tokenBurst);
        bucket("address-requests-per-minute", addressRequestsPerMinute, addressBurst);
        atLeastOne("max-tracked-keys", maxTrackedKeys);
    }

    private static void atLeastOne(String key, int value) {
        if (value < 1) {
            throw new IllegalArgumentException(
                    "tcms.rate-limit.unauthenticated." + key + " must be at least 1, was " + value);
        }
    }

    private static void positive(String key, Duration value) {
        if (value == null || value.isZero() || value.isNegative()) {
            throw new IllegalArgumentException("tcms.rate-limit.unauthenticated." + key
                    + " must be a positive duration, was " + value);
        }
    }

    /** A burst above its rate is refused for the reason {@link RateLimitProperties} gives. */
    private static void bucket(String rateKey, int perMinute, int burst) {
        atLeastOne(rateKey, perMinute);
        atLeastOne(rateKey + " burst", burst);
        if (burst > perMinute) {
            throw new IllegalArgumentException("tcms.rate-limit.unauthenticated." + rateKey
                    + ": burst (" + burst + ") must not exceed the per-minute rate (" + perMinute
                    + ")");
        }
    }
}
