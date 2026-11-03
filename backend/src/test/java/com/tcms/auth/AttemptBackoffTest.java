package com.tcms.auth;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;

/**
 * The lockout arithmetic — lock after N, unlock after the window, doubling, the cap, forgiveness —
 * against a clock the test moves. No Spring, no container.
 */
@DisplayName("AttemptBackoff — lock after N, double on repeat, never past the cap")
class AttemptBackoffTest {

    private static final String KEY = "victim@example.test";

    private final TestClock clock = new TestClock("2026-11-03T10:00:00Z");

    /** 5 in 15 minutes lock for 15, doubling to 24 hours. */
    private final AttemptBackoff<String> backoff = new AttemptBackoff<>("test",
            new AttemptBackoff.Policy(5, Duration.ofMinutes(15), Duration.ofMinutes(15),
                    Duration.ofHours(24)),
            clock, 1000);

    private void attempts(int count) {
        for (int i = 0; i < count; i++) {
            assertThat(backoff.acquire(KEY).decision().allowed())
                    .as("attempt %d of %d", i + 1, count)
                    .isTrue();
        }
    }

    @Nested
    @DisplayName("Locking")
    class Locking {

        @Test
        @DisplayName("five attempts are verified; the sixth is refused with the lock's remaining time")
        void locksAfterN() {
            attempts(5);

            RateDecision sixth = backoff.acquire(KEY).decision();
            assertThat(sixth.allowed()).isFalse();
            assertThat(sixth.retryAfter()).isEqualTo(Duration.ofMinutes(15));

            clock.advance(Duration.ofMinutes(10));
            assertThat(backoff.acquire(KEY).decision().retryAfter())
                    .as("the wait shrinks as the lock runs, and refused attempts do not extend it")
                    .isEqualTo(Duration.ofMinutes(5));
        }

        @Test
        @DisplayName("another key is untouched by one key's lock")
        void keysAreIndependent() {
            attempts(5);
            assertThat(backoff.acquire(KEY).decision().allowed()).isFalse();
            assertThat(backoff.acquire("someone-else@example.test").decision().allowed()).isTrue();
        }

        @Test
        @DisplayName("an attempt counts when it starts — concurrent guesses cannot all slip under")
        void countedAtAcquireNotAtFailure() {
            // Nothing reports an outcome here: five requests in flight at once, all admitted,
            // and the sixth is already refused before any of them has failed.
            for (int i = 0; i < 5; i++) {
                backoff.acquire(KEY);
            }
            assertThat(backoff.acquire(KEY).decision().allowed()).isFalse();
        }

        @Test
        @DisplayName("the window runs from the first attempt; attempts spread wider never lock")
        void windowExpires() {
            attempts(4);
            clock.advance(Duration.ofMinutes(15));
            attempts(4);
            assertThat(backoff.acquire(KEY).decision().allowed())
                    .as("the fifth of a NEW window")
                    .isTrue();
        }
    }

    @Nested
    @DisplayName("Unlocking")
    class Unlocking {

        @Test
        @DisplayName("the lock ends after its window and the next attempt is verified")
        void unlocksAfterTheLock() {
            attempts(5);
            clock.advance(Duration.ofMinutes(15).minusSeconds(1));
            assertThat(backoff.acquire(KEY).decision().allowed()).isFalse();

            clock.advance(Duration.ofSeconds(1));
            assertThat(backoff.acquire(KEY).decision().allowed()).isTrue();
        }

        @Test
        @DisplayName("a success after the lock forgets everything, including the doubling")
        void successResets() {
            attempts(5);
            clock.advance(Duration.ofMinutes(15));
            attempts(1);
            backoff.succeeded(KEY);

            attempts(5);
            assertThat(backoff.acquire(KEY).decision().retryAfter())
                    .as("back to the first lock, not the second")
                    .isEqualTo(Duration.ofMinutes(15));
        }

        @Test
        @DisplayName("a mistyped password then the right one never comes near a lock")
        void successForgetsEarlierFailures() {
            attempts(4);
            backoff.succeeded(KEY);
            attempts(4);
            assertThat(backoff.acquire(KEY).decision().allowed()).isTrue();
        }

        @Test
        @DisplayName("release hands back an attempt nothing verified")
        void releaseUndoes() {
            attempts(4);
            backoff.acquire(KEY).release();
            assertThat(backoff.acquire(KEY).decision().allowed())
                    .as("the released attempt did not count, so this is the fifth")
                    .isTrue();
            assertThat(backoff.acquire(KEY).decision().allowed()).isFalse();
        }

        @Test
        @DisplayName("release of the very first attempt leaves nothing tracked")
        void releaseOfFirstForgets() {
            backoff.acquire(KEY).release();
            assertThat(backoff.tracked()).isZero();
        }
    }

    @Nested
    @DisplayName("Backoff")
    class Backoff {

        @Test
        @DisplayName("each repeat lock doubles: 15m, 30m, 1h, 2h …")
        void doubles() {
            Duration expected = Duration.ofMinutes(15);
            for (int lock = 0; lock < 4; lock++) {
                attempts(5);
                RateDecision refused = backoff.acquire(KEY).decision();
                assertThat(refused.retryAfter()).as("lock %d", lock + 1).isEqualTo(expected);
                clock.advance(expected);
                expected = expected.multipliedBy(2);
            }
        }

        @Test
        @DisplayName("no lock exceeds the 24-hour cap, however many came before it")
        void capped() {
            for (int lock = 0; lock < 12; lock++) {
                attempts(5);
                RateDecision refused = backoff.acquire(KEY).decision();
                assertThat(refused.retryAfter()).isLessThanOrEqualTo(Duration.ofHours(24));
                clock.advance(refused.retryAfter());
            }
            attempts(5);
            assertThat(backoff.acquire(KEY).decision().retryAfter())
                    .isEqualTo(Duration.ofHours(24));
        }

        @Test
        @DisplayName("the arithmetic itself never overflows")
        void lockForIsBounded() {
            assertThat(backoff.lockFor(0)).isEqualTo(Duration.ofMinutes(15));
            assertThat(backoff.lockFor(3)).isEqualTo(Duration.ofHours(2));
            assertThat(backoff.lockFor(Integer.MAX_VALUE)).isEqualTo(Duration.ofHours(24));
        }

        @Test
        @DisplayName("a key quiet for a whole cap after its lock is forgiven — the doubling restarts")
        void forgiven() {
            attempts(5);
            clock.advance(Duration.ofMinutes(15));
            attempts(5);
            assertThat(backoff.acquire(KEY).decision().retryAfter())
                    .isEqualTo(Duration.ofMinutes(30));

            clock.advance(Duration.ofMinutes(30).plus(Duration.ofHours(24)));
            attempts(5);
            assertThat(backoff.acquire(KEY).decision().retryAfter())
                    .isEqualTo(Duration.ofMinutes(15));
        }
    }

    @Test
    @DisplayName("at the cap, keys indistinguishable from never-seen are evicted; live ones are not")
    void evictsOnlyIdleKeys() {
        AttemptBackoff<String> small = new AttemptBackoff<>("test",
                new AttemptBackoff.Policy(2, Duration.ofMinutes(15), Duration.ofMinutes(15),
                        Duration.ofHours(24)),
                clock, 2);
        small.acquire("idle");
        small.acquire("locked");
        small.acquire("locked");
        clock.advance(Duration.ofMinutes(16));

        small.acquire("new");

        assertThat(small.tracked()).as("'idle' dropped, 'locked' kept, 'new' added").isEqualTo(2);
        clock.advance(Duration.ofMinutes(1));
        assertThat(small.acquire("locked").decision().allowed())
                .as("the locked key's history survived eviction: its lock was served, but the "
                        + "next one will double")
                .isTrue();
    }
}
