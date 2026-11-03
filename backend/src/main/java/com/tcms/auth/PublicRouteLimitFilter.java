package com.tcms.auth;

import com.tcms.api.Problem;
import com.tcms.api.ProblemWriter;
import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import java.io.IOException;
import java.time.Clock;
import java.time.Duration;
import java.util.Optional;
import org.springframework.boot.autoconfigure.condition.ConditionalOnWebApplication;
import org.springframework.http.HttpHeaders;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

/**
 * Bounds every unauthenticated route under {@code /api/v1/auth/} except sign-in itself — redeeming
 * an invitation, the SSO and social legs, provider discovery, the LDAP form. Sign-in has
 * {@link SignInGuard}, which needs the outcome and so lives in the controller.
 *
 * <h2>Three buckets, in this order</h2>
 *
 * <ol>
 *   <li><strong>Per client address</strong>, when there is one ({@link ClientAddress}). First, so
 *       one source that is over its own limit spends nothing everybody else shares.</li>
 *   <li><strong>Global</strong>, across all of these routes together. Guessing an invitation token
 *       means trying many different values, which no per-value count ever sees; this is the bound
 *       that makes guessing slow. It is also what bounds the per-token map: a new key costs a
 *       global permit before a bucket is created for it, so strangers can only add keys at this
 *       rate, and a bucket is evicted as soon as it has refilled.</li>
 *   <li><strong>Per token value</strong> — the invitation token in the path, or the OAuth
 *       {@code state} on a callback — so one link cannot be hammered. A refusal here hands the
 *       global permit back: the per-token bound already handled it, and a single hammered link
 *       should not take the instance's whole allowance with it.</li>
 * </ol>
 *
 * <p>The 429 is written before dispatch, like {@link RateLimitFilter}'s: nothing ran, and the call
 * may be retried as-is after {@code Retry-After}.
 *
 * <h2>Token misses are logged on the way out</h2>
 *
 * <p>A 404 on an invitation route — a token that does not exist, has expired or was redeemed — is
 * this surface's failed authentication. It is logged here, after the handler answered, through
 * {@link AbuseLog}, with the token replaced by {@code {token}} in the route, because an invitation
 * token in a log is a credential in a log. (The LDAP form's 401 is logged by its controller, which
 * knows the address that was typed.)
 */
@Component
// Non-web CLI runs have no request to filter. Same condition as SecurityConfiguration.
@ConditionalOnWebApplication(type = ConditionalOnWebApplication.Type.SERVLET)
public class PublicRouteLimitFilter extends OncePerRequestFilter {

    static final String PREFIX = "/api/v1/auth/";
    private static final String INVITATIONS = PREFIX + "invitations/";

    /** Longer than any token this API issues; a longer value is bounded, never trusted. */
    private static final int MAX_TOKEN_KEY = 128;

    private final RateLimitProperties limits;
    private final ProblemWriter problems;
    private final Clock clock;
    private final KeyedBuckets<String> addresses;
    private final GcraBucket global;
    private final KeyedBuckets<String> tokens;

    PublicRouteLimitFilter(
            RateLimitProperties limits, UnauthenticatedLimitProperties unauthenticated,
            ProblemWriter problems, Clock clock) {
        this.limits = limits;
        this.problems = problems;
        this.clock = clock;
        this.addresses = new KeyedBuckets<>("client address", unauthenticated.addressBurst(),
                unauthenticated.addressRequestsPerMinute(), unauthenticated.maxTrackedKeys());
        this.global = new GcraBucket(
                unauthenticated.routeBurst(), unauthenticated.routeRequestsPerMinute());
        this.tokens = new KeyedBuckets<>("invitation token or OAuth state",
                unauthenticated.tokenBurst(), unauthenticated.tokenRequestsPerMinute(),
                unauthenticated.maxTrackedKeys());
    }

    /**
     * What a request is, for the limits and for the log.
     *
     * @param route the path as it may be logged — the token replaced by a placeholder
     * @param token the value the per-token bucket counts, or null when the route carries none
     */
    record Route(String route, String token) {

        static Route of(HttpServletRequest request) {
            String path = request.getRequestURI();
            if (path.startsWith(INVITATIONS)) {
                String rest = path.substring(INVITATIONS.length());
                int slash = rest.indexOf('/');
                String token = slash < 0 ? rest : rest.substring(0, slash);
                String suffix = slash < 0 ? "" : rest.substring(slash);
                return new Route(INVITATIONS + "{token}" + suffix, bounded(token));
            }
            if (path.endsWith("/callback")) {
                return new Route(path, bounded(request.getParameter("state")));
            }
            return new Route(path, null);
        }

        private static String bounded(String value) {
            if (value == null || value.isEmpty()) {
                return null;
            }
            return value.length() > MAX_TOKEN_KEY ? value.substring(0, MAX_TOKEN_KEY) : value;
        }
    }

    /** Sign-in has its own guard, and signing out is not something a stranger can abuse. */
    @Override
    protected boolean shouldNotFilter(HttpServletRequest request) {
        String path = request.getRequestURI();
        return !path.startsWith(PREFIX)
                || path.equals(PREFIX + "login")
                || path.equals(PREFIX + "logout");
    }

    @Override
    protected void doFilterInternal(
            HttpServletRequest request, HttpServletResponse response, FilterChain chain)
            throws ServletException, IOException {

        Route route = Route.of(request);
        if (limits.enabled()) {
            Optional<RateRefusal> refusal = admit(request, route);
            if (refusal.isPresent()) {
                AbuseLog.rateLimited(request, route.route(), "-", refusal.get().limit(),
                        refusal.get().retryAfter());
                refuse(response, refusal.get().retryAfter());
                return;
            }
        }

        chain.doFilter(request, response);

        if (response.getStatus() == HttpServletResponse.SC_NOT_FOUND && route.token() != null
                && route.route().startsWith(INVITATIONS)) {
            AbuseLog.authFailed(request, route.route(), "-", "token_not_redeemable");
        }
    }

    private record RateRefusal(Duration retryAfter, String limit) {
    }

    private Optional<RateRefusal> admit(HttpServletRequest request, Route route) {
        long now = clock.instant().toEpochMilli();

        Optional<String> address = ClientAddress.keyOf(request);
        if (address.isPresent()) {
            RateDecision byAddress = addresses.spend(address.get(), now);
            if (!byAddress.allowed()) {
                return Optional.of(new RateRefusal(byAddress.retryAfter(), "address"));
            }
        }

        RateDecision overall = global.spend(now);
        if (!overall.allowed()) {
            return Optional.of(new RateRefusal(overall.retryAfter(), "global"));
        }

        if (route.token() != null) {
            RateDecision byToken = tokens.spend(route.token(), now);
            if (!byToken.allowed()) {
                global.refund();
                return Optional.of(new RateRefusal(byToken.retryAfter(), "token"));
            }
        }
        return Optional.empty();
    }

    private void refuse(HttpServletResponse response, Duration retryAfter) throws IOException {
        long seconds = retryAfter.toSeconds();
        response.setHeader(HttpHeaders.RETRY_AFTER, Long.toString(seconds));
        problems.write(response, Problem.tooManyRequests(
                "Too many requests. Wait %d second%s and try again. Nothing was changed by this call."
                        .formatted(seconds, seconds == 1 ? "" : "s")));
    }

    /** Visible for testing. */
    int trackedTokens() {
        return tokens.size();
    }
}
