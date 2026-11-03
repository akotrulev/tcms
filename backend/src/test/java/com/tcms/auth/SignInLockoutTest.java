package com.tcms.auth;

import static org.assertj.core.api.Assertions.assertThat;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;

import com.fasterxml.jackson.databind.ObjectMapper;
import com.tcms.IntegrationTestBase;
import com.tcms.identity.InvitationService;
import com.tcms.provisioning.CompanyProvisioningService;
import com.tcms.provisioning.ProvisionCompanyRequest;
import com.tcms.provisioning.ProvisionCompanyResult;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.MvcResult;
import org.springframework.test.web.servlet.request.MockHttpServletRequestBuilder;

/**
 * The unauthenticated limits over HTTP — what the manual check from a phone does, and the routes
 * a stranger can reach.
 *
 * <p>~~005 S10: per address and silent~~ → since 2026-11-03 per account, per real address and
 * global, answered 429 with {@code Retry-After}. The arithmetic (unlock, doubling, the cap, the
 * global ceiling) is asserted against a moving clock in {@code AttemptBackoffTest} and
 * {@code SignInGuardTest}; this asserts the wiring and the response.
 */
@AutoConfigureMockMvc
@TestPropertySource(properties = {
        "tcms.rate-limit.enabled=true",
        "tcms.rate-limit.sign-in-attempts=3",
        "tcms.rate-limit.sign-in-lockout=15m",
        "tcms.rate-limit.unauthenticated.account-attempts=5",
        // The global ceiling is asserted in SignInGuardTest; here it must stay out of the way of
        // the per-account and per-address assertions sharing this context.
        "tcms.rate-limit.unauthenticated.failed-sign-ins-per-minute=1000",
        "tcms.rate-limit.unauthenticated.failed-sign-in-burst=1000",
        "tcms.rate-limit.unauthenticated.token-requests-per-minute=10",
        "tcms.rate-limit.unauthenticated.token-burst=5",
})
@DisplayName("Sign-in and invitation limits over HTTP — 429 with Retry-After")
class SignInLockoutTest extends IntegrationTestBase {

    private static final String PASSWORD = "correct-horse-battery";

    @Autowired
    private MockMvc mvc;

    @Autowired
    private ObjectMapper json;

    @Autowired
    private CompanyProvisioningService provisioning;

    @Autowired
    private InvitationService invitations;

    @Test
    @DisplayName("ten wrong passwords for one account give 429; a different account still signs in")
    void accountLockout() throws Exception {
        String victim = activated("lockout-victim");
        String colleague = activated("lockout-colleague");

        for (int attempt = 1; attempt <= 5; attempt++) {
            MvcResult wrong = login(victim, "wrong-password-entirely", null);
            assertThat(wrong.getResponse().getStatus()).as("attempt %d", attempt).isEqualTo(401);
            assertThat(wrong.getResponse().getContentAsString())
                    .as("a wrong password is still told nothing")
                    .isEmpty();
        }
        for (int attempt = 6; attempt <= 10; attempt++) {
            assertTooMany(login(victim, "wrong-password-entirely", null));
        }

        assertTooMany(login(victim, PASSWORD, null));

        assertThat(login(colleague, PASSWORD, null).getResponse().getStatus())
                .as("the lock is on the account, not the instance")
                .isEqualTo(200);
    }

    @Test
    @DisplayName("an address nobody has locks exactly like a real account — a 429 reveals nothing")
    void unknownAccountLocksIdentically() throws Exception {
        String real = activated("lockout-real");
        String nobody = "nobody@lockout-unknown.test";

        MvcResult realLocked = null;
        MvcResult nobodyLocked = null;
        for (int attempt = 1; attempt <= 6; attempt++) {
            realLocked = login(real, "wrong-password-entirely", null);
            nobodyLocked = login(nobody, "wrong-password-entirely", null);
        }

        assertTooMany(realLocked);
        assertTooMany(nobodyLocked);
        assertThat(nobodyLocked.getResponse().getHeaderNames())
                .isEqualTo(realLocked.getResponse().getHeaderNames());
        assertThat(nobodyLocked.getResponse().getContentAsString())
                .isEqualTo(realLocked.getResponse().getContentAsString());
    }

    @Test
    @DisplayName("from a real client address, one source sweeping accounts is refused at its limit")
    void addressLockout() throws Exception {
        for (int attempt = 0; attempt < 3; attempt++) {
            assertThat(login("sweep" + attempt + "@lockout-address.test", "guess", "203.0.113.9")
                    .getResponse().getStatus()).isEqualTo(401);
        }
        assertTooMany(login("sweep3@lockout-address.test", "guess", "203.0.113.9"));

        assertThat(login("sweep3@lockout-address.test", "guess", "198.51.100.4")
                .getResponse().getStatus())
                .as("another address is unaffected — and so is the account the refused try named")
                .isEqualTo(401);
    }

    @Test
    @DisplayName("from 127.0.0.1 — Caddy without PROXY protocol — the per-address lock stands aside")
    void loopbackIsNotOneSharedAddress() throws Exception {
        for (int attempt = 0; attempt < 4; attempt++) {
            assertThat(login("loop" + attempt + "@lockout-loopback.test", "guess", "127.0.0.1")
                    .getResponse().getStatus())
                    .as("four failures from 'one address' that is really everybody")
                    .isEqualTo(401);
        }
    }

    @Test
    @DisplayName("one invitation token: 404s up to its burst, then 429 with Retry-After")
    void invitationTokenIsLimited() throws Exception {
        for (int attempt = 0; attempt < 5; attempt++) {
            assertThat(mvc.perform(get("/api/v1/auth/invitations/not-a-real-token"))
                    .andReturn().getResponse().getStatus()).isEqualTo(404);
        }
        MvcResult refused = mvc.perform(get("/api/v1/auth/invitations/not-a-real-token"))
                .andReturn();
        assertThat(refused.getResponse().getStatus()).isEqualTo(429);
        assertThat(Integer.parseInt(refused.getResponse().getHeader("Retry-After"))).isPositive();
        assertThat(refused.getResponse().getContentType()).startsWith("application/problem+json");
    }

    private void assertTooMany(MvcResult result) throws Exception {
        assertThat(result.getResponse().getStatus()).isEqualTo(429);
        String retryAfter = result.getResponse().getHeader("Retry-After");
        assertThat(retryAfter).as("Retry-After is always present").isNotNull();
        assertThat(Integer.parseInt(retryAfter)).isBetween(1, 15 * 60);
        assertThat(result.getResponse().getContentType()).startsWith("application/problem+json");
        assertThat(result.getResponse().getContentAsString())
                .contains("Too many sign-in attempts")
                .doesNotContain("account")
                .doesNotContain("address");
    }

    private String activated(String slug) {
        ProvisionCompanyResult result = provisioning.provision(ProvisionCompanyRequest.of(
                slug, "Lockout " + slug, "admin@" + slug + ".test", "Admin " + slug));
        String token = result.invitationLink().orElseThrow().replaceAll(".*\\?token=", "");
        assertThat(invitations.accept(token, PASSWORD))
                .isInstanceOf(InvitationService.Accepted.class);
        return "admin@" + slug + ".test";
    }

    private MvcResult login(String email, String password, String remoteAddr) throws Exception {
        MockHttpServletRequestBuilder request = post("/api/v1/auth/login")
                .contentType(MediaType.APPLICATION_JSON)
                .content(json.writeValueAsString(
                        new AuthController.LoginRequest(email, password, false)));
        if (remoteAddr != null) {
            request.with(servlet -> {
                servlet.setRemoteAddr(remoteAddr);
                return servlet;
            });
        }
        return mvc.perform(request).andReturn();
    }
}
