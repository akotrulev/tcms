package com.tcms.auth;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.Optional;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;

/**
 * The three bounds composed — per address, global, per account — against a clock the test moves.
 * {@code SignInLockoutTest} asserts the same behaviour over HTTP.
 */
@DisplayName("SignInGuard — per account, per address, and a global ceiling on failures")
class SignInGuardTest {

    private static final Optional<String> NO_ADDRESS = Optional.empty();

    private final TestClock clock = new TestClock("2026-11-03T10:00:00Z");

    /** Account: 5 / 15m. Address: 10 / 15m. Global: 10 failures a minute, 10 at once. */
    private SignInGuard guard(boolean enabled) {
        return new SignInGuard(
                new RateLimitProperties(enabled, 600, 120, 10_000, 10, Duration.ofMinutes(15)),
                new UnauthenticatedLimitProperties(5, Duration.ofMinutes(15),
                        Duration.ofMinutes(15), Duration.ofHours(24), 10, 10, 120, 60, 10, 5, 60,
                        30, 10_000),
                clock);
    }

    private static SignInGuard.Admission fail(SignInGuard guard, String email, Optional<String> ip) {
        return guard.admit(email, ip);
    }

    private static SignInGuard.Refused refused(SignInGuard.Admission admission) {
        assertThat(admission).isInstanceOf(SignInGuard.Refused.class);
        return (SignInGuard.Refused) admission;
    }

    @Test
    @DisplayName("ten wrong passwords for one account: refused from the sixth, with Retry-After")
    void accountLock() {
        SignInGuard guard = guard(true);
        for (int i = 0; i < 5; i++) {
            assertThat(fail(guard, "victim@example.test", NO_ADDRESS))
                    .isInstanceOf(SignInGuard.Admitted.class);
        }
        for (int i = 5; i < 10; i++) {
            SignInGuard.Refused refusal = refused(fail(guard, "victim@example.test", NO_ADDRESS));
            assertThat(refusal.limit()).isEqualTo("account");
            assertThat(refusal.retryAfter()).isEqualTo(Duration.ofMinutes(15));
        }

        assertThat(guard.admit("colleague@example.test", NO_ADDRESS))
                .as("a different account still gets in")
                .isInstanceOf(SignInGuard.Admitted.class);
    }

    @Test
    @DisplayName("the account key is the address as typed — case and padding do not dodge it")
    void accountKeyIsNormalised() {
        SignInGuard guard = guard(true);
        for (int i = 0; i < 5; i++) {
            fail(guard, i % 2 == 0 ? "Victim@Example.TEST" : "  victim@example.test ", NO_ADDRESS);
        }
        assertThat(guard.admit("victim@example.test", NO_ADDRESS))
                .isInstanceOf(SignInGuard.Refused.class);
    }

    @Test
    @DisplayName("the right password after the lock is served gets in, and resets the count")
    void successAfterLockResets() {
        SignInGuard guard = guard(true);
        for (int i = 0; i < 5; i++) {
            fail(guard, "victim@example.test", NO_ADDRESS);
        }
        clock.advance(Duration.ofMinutes(15));

        SignInGuard.Admission rightPassword = guard.admit("victim@example.test", NO_ADDRESS);
        assertThat(rightPassword).isInstanceOf(SignInGuard.Admitted.class);
        ((SignInGuard.Admitted) rightPassword).pass().succeeded();

        for (int i = 0; i < 5; i++) {
            assertThat(fail(guard, "victim@example.test", NO_ADDRESS))
                    .as("a fresh count of five, not a doubled lock after one")
                    .isInstanceOf(SignInGuard.Admitted.class);
        }
    }

    @Test
    @DisplayName("credential stuffing — one try each across many accounts — hits the global ceiling")
    void globalCeiling() {
        SignInGuard guard = guard(true);
        for (int i = 0; i < 10; i++) {
            assertThat(fail(guard, "account" + i + "@example.test", NO_ADDRESS))
                    .isInstanceOf(SignInGuard.Admitted.class);
        }

        SignInGuard.Refused refusal = refused(guard.admit("account10@example.test", NO_ADDRESS));
        assertThat(refusal.limit()).isEqualTo("global");
        assertThat(refusal.retryAfter())
                .as("one failure's worth of refill at 10 a minute")
                .isEqualTo(Duration.ofSeconds(6));

        clock.advance(Duration.ofSeconds(6));
        assertThat(guard.admit("account10@example.test", NO_ADDRESS))
                .as("the ceiling slows the run down; it does not stop sign-in for good")
                .isInstanceOf(SignInGuard.Admitted.class);
    }

    @Test
    @DisplayName("the ceiling counts failures: successful sign-ins hand their slot back")
    void successesDoNotFillTheCeiling() {
        SignInGuard guard = guard(true);
        for (int i = 0; i < 50; i++) {
            SignInGuard.Admission admission = guard.admit("user" + i + "@example.test", NO_ADDRESS);
            assertThat(admission).isInstanceOf(SignInGuard.Admitted.class);
            ((SignInGuard.Admitted) admission).pass().succeeded();
        }
    }

    @Test
    @DisplayName("an account-lock refusal does not spend the global ceiling")
    void lockedAccountDoesNotDrainTheCeiling() {
        SignInGuard guard = guard(true);
        for (int i = 0; i < 5; i++) {
            fail(guard, "victim@example.test", NO_ADDRESS);
        }
        for (int i = 0; i < 100; i++) {
            fail(guard, "victim@example.test", NO_ADDRESS);
        }
        for (int i = 0; i < 5; i++) {
            assertThat(guard.admit("other" + i + "@example.test", NO_ADDRESS))
                    .as("five failures spent, five left — the hundred refusals cost nothing")
                    .isInstanceOf(SignInGuard.Admitted.class);
        }
    }

    @Test
    @DisplayName("with a real address, one source cannot sweep accounts past its own limit")
    void addressLock() {
        SignInGuard guard = guard(true);
        Optional<String> attacker = Optional.of("203.0.113.9");
        for (int i = 0; i < 10; i++) {
            fail(guard, (i % 3) + "@example.test", attacker);
        }
        // Past the global ceiling's refill (those ten also spent it), well inside the address lock.
        clock.advance(Duration.ofMinutes(1));

        SignInGuard.Refused refusal = refused(guard.admit("fresh@example.test", attacker));
        assertThat(refusal.limit()).isEqualTo("address");

        assertThat(guard.admit("fresh@example.test", Optional.of("198.51.100.4")))
                .as("another address is unaffected, and the refused attempt never charged the "
                        + "account it named")
                .isInstanceOf(SignInGuard.Admitted.class);
    }

    @Test
    @DisplayName("a refusal by the global ceiling hands the address its attempt back")
    void laterRefusalReleasesTheAddress() {
        SignInGuard guard = guard(true);
        for (int i = 0; i < 10; i++) {
            fail(guard, "a" + i + "@example.test", NO_ADDRESS);
        }
        Optional<String> bystander = Optional.of("198.51.100.4");
        for (int i = 0; i < 20; i++) {
            assertThat(guard.admit("b" + i + "@example.test", bystander))
                    .isInstanceOf(SignInGuard.Refused.class);
        }
        clock.advance(Duration.ofMinutes(1));
        assertThat(guard.admit("b@example.test", bystander))
                .as("twenty global refusals did not use up the bystander's ten attempts")
                .isInstanceOf(SignInGuard.Admitted.class);
    }

    @Test
    @DisplayName("disabled, nothing is counted")
    void disabled() {
        SignInGuard guard = guard(false);
        for (int i = 0; i < 100; i++) {
            assertThat(guard.admit("victim@example.test", NO_ADDRESS))
                    .isInstanceOf(SignInGuard.Admitted.class);
        }
    }
}
