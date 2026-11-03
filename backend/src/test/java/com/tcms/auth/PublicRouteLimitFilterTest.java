package com.tcms.auth;

import static org.assertj.core.api.Assertions.assertThat;

import com.fasterxml.jackson.databind.ObjectMapper;
import com.tcms.api.ProblemWriter;
import java.time.Duration;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.springframework.mock.web.MockFilterChain;
import org.springframework.mock.web.MockHttpServletRequest;
import org.springframework.mock.web.MockHttpServletResponse;

/**
 * The unauthenticated-route limits, driven through the filter with servlet doubles: per token
 * value, global, per address, 429 with Retry-After — and which routes it leaves alone.
 */
@DisplayName("PublicRouteLimitFilter — invitation and OAuth tokens cannot be guessed at speed")
class PublicRouteLimitFilterTest {

    private final TestClock clock = new TestClock("2026-11-03T10:00:00Z");

    /** Global 20/min burst 10; per token 5/min burst 3; per address 10/min burst 5. */
    private final PublicRouteLimitFilter filter = new PublicRouteLimitFilter(
            new RateLimitProperties(true, 600, 120, 10_000, 10, Duration.ofMinutes(15)),
            new UnauthenticatedLimitProperties(5, Duration.ofMinutes(15), Duration.ofMinutes(15),
                    Duration.ofHours(24), 20, 20, 20, 10, 5, 3, 10, 5, 10_000),
            new ProblemWriter(new ObjectMapper()),
            clock);

    private MockHttpServletResponse call(String method, String path, String remoteAddr)
            throws Exception {
        MockHttpServletRequest request = new MockHttpServletRequest(method, path);
        request.setRemoteAddr(remoteAddr);
        if (path.contains("?")) {
            request.setRequestURI(path.substring(0, path.indexOf('?')));
            request.setQueryString(path.substring(path.indexOf('?') + 1));
            for (String pair : request.getQueryString().split("&")) {
                String[] kv = pair.split("=", 2);
                request.addParameter(kv[0], kv[1]);
            }
        }
        MockHttpServletResponse response = new MockHttpServletResponse();
        filter.doFilter(request, response, new MockFilterChain());
        return response;
    }

    private MockHttpServletResponse get(String path) throws Exception {
        return call("GET", path, "127.0.0.1");
    }

    @Test
    @DisplayName("one invitation token: its burst, then 429 with Retry-After and a Problem body")
    void perToken() throws Exception {
        for (int i = 0; i < 3; i++) {
            assertThat(get("/api/v1/auth/invitations/tok-1").getStatus()).isEqualTo(200);
        }
        MockHttpServletResponse refused = call("POST", "/api/v1/auth/invitations/tok-1/accept",
                "127.0.0.1");
        assertThat(refused.getStatus())
                .as("preview and accept share the token's bucket")
                .isEqualTo(429);
        assertThat(refused.getHeader("Retry-After")).isEqualTo("12");
        assertThat(refused.getContentType()).startsWith("application/problem+json");
        assertThat(refused.getContentAsString()).contains("\"status\":429").contains("12 seconds");

        assertThat(get("/api/v1/auth/invitations/tok-2").getStatus())
                .as("another token is unaffected")
                .isEqualTo(200);

        clock.advance(Duration.ofSeconds(12));
        assertThat(get("/api/v1/auth/invitations/tok-1").getStatus()).isEqualTo(200);
    }

    @Test
    @DisplayName("guessing many different tokens hits the global bound")
    void globalBoundStopsGuessing() throws Exception {
        for (int i = 0; i < 10; i++) {
            assertThat(get("/api/v1/auth/invitations/guess-" + i).getStatus()).isEqualTo(200);
        }
        MockHttpServletResponse refused = get("/api/v1/auth/invitations/guess-10");
        assertThat(refused.getStatus()).isEqualTo(429);
        assertThat(refused.getHeader("Retry-After")).isEqualTo("3");
        assertThat(filter.trackedTokens())
                .as("the refused guess never got a bucket — the global bound is what bounds the map")
                .isEqualTo(10);
    }

    @Test
    @DisplayName("a hammered token is refused by its own bucket and does not drain the global one")
    void tokenRefusalRefundsGlobal() throws Exception {
        for (int i = 0; i < 50; i++) {
            get("/api/v1/auth/invitations/hammered");
        }
        for (int i = 0; i < 7; i++) {
            assertThat(get("/api/v1/auth/invitations/other-" + i).getStatus())
                    .as("3 spent by the hammered token, 7 of the global burst left")
                    .isEqualTo(200);
        }
    }

    @Test
    @DisplayName("the OAuth state on a callback is the token")
    void callbackStateIsKeyed() throws Exception {
        for (int i = 0; i < 3; i++) {
            get("/api/v1/auth/sso/callback?state=s1&code=c" + i);
        }
        assertThat(get("/api/v1/auth/sso/callback?state=s1&code=x").getStatus()).isEqualTo(429);
        assertThat(get("/api/v1/auth/social/callback?state=s2&code=x").getStatus()).isEqualTo(200);
    }

    @Test
    @DisplayName("with a real address, one source is bounded before it spends the shared budget")
    void perAddress() throws Exception {
        for (int i = 0; i < 5; i++) {
            assertThat(call("POST", "/api/v1/auth/providers", "203.0.113.9").getStatus())
                    .isEqualTo(200);
        }
        assertThat(call("POST", "/api/v1/auth/providers", "203.0.113.9").getStatus())
                .isEqualTo(429);
        for (int i = 0; i < 5; i++) {
            assertThat(call("POST", "/api/v1/auth/providers", "198.51.100.4").getStatus())
                    .as("the first address's refusals left the global burst to everyone else")
                    .isEqualTo(200);
        }
    }

    @Test
    @DisplayName("sign-in, sign-out and authenticated routes are not this filter's")
    void scope() throws Exception {
        for (int i = 0; i < 100; i++) {
            assertThat(call("POST", "/api/v1/auth/login", "127.0.0.1").getStatus()).isEqualTo(200);
            assertThat(call("POST", "/api/v1/auth/logout", "127.0.0.1").getStatus()).isEqualTo(200);
            assertThat(get("/api/v1/projects").getStatus()).isEqualTo(200);
        }
    }

    @Test
    @DisplayName("the logged route never carries the invitation token")
    void routeTemplateHidesTheToken() {
        MockHttpServletRequest request =
                new MockHttpServletRequest("POST", "/api/v1/auth/invitations/secret-token/accept");
        PublicRouteLimitFilter.Route route = PublicRouteLimitFilter.Route.of(request);
        assertThat(route.route()).isEqualTo("/api/v1/auth/invitations/{token}/accept");
        assertThat(route.token()).isEqualTo("secret-token");
    }
}
