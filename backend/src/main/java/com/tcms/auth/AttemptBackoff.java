package com.tcms.auth;

import java.time.Clock;
import java.time.Duration;
import java.time.Instant;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;

/**
 * A lockout with exponential backoff, per key: {@code attempts} inside {@code window} lock the key
 * for {@code lockout}, the next lock lasts twice as long, and no lock lasts longer than
 * {@code maxLockout}. Keyed by account in {@link SignInGuard}, and by address there too.
 *
 * <h2>An attempt is counted when it starts, not when it fails</h2>
 *
 * <p>The obvious shape — check, verify the password, record the failure — has a gap the size of
 * a bcrypt verification between the check and the record. A thousand requests sent at once all
 * pass the check before the first failure is written, and the lockout has admitted a thousand
 * guesses. So {@link #acquire} counts the attempt atomically with the check, and the caller
 * reports only the outcome that <em>changes</em> the count: {@link #succeeded} forgets the key,
 * and {@link Ticket#release} hands the attempt back when nothing was verified after all.
 *
 * <h2>A lockout must not be a way to keep somebody out forever</h2>
 *
 * <p>Keying on an account means a stranger who knows an address can lock it. Three things bound
 * that: the lock is <strong>capped</strong> at {@code maxLockout}; once a lock has been served,
 * the correct password gets in and a success <strong>forgets everything</strong>; and a key that
 * stays quiet for a full {@code maxLockout} after its last lock is <strong>forgiven</strong> — the
 * doubling starts again from {@code lockout}, so one bad week is not a permanent 24-hour sentence.
 *
 * <h2>In memory, in one process</h2>
 *
 * <p>The same trade {@link TokenRateLimiter} made: TCMS is one deployable, a second replica
 * multiplies every bound by the replica count, and a restart forgets every lock. The map is bounded
 * by evicting keys that are indistinguishable from never-seen; past that it grows with a warning,
 * because an untracked key is an unlimited one.
 */
final class AttemptBackoff<K> {

    private static final Logger log = LoggerFactory.getLogger(AttemptBackoff.class);

    /**
     * @param attempts   how many attempts inside {@code window} lock the key. The last of them is
     *                   still verified — the lock refuses the one after.
     * @param window     how long a count lives, measured from its first attempt so that guessing
     *                   cannot keep a window open.
     * @param lockout    the first lock. Each further lock doubles it.
     * @param maxLockout the cap on any one lock, and the quiet period after which a key's history
     *                   is forgiven.
     */
    record Policy(int attempts, Duration window, Duration lockout, Duration maxLockout) {
    }

    /**
     * @param locks       how many locks this key has served since it was last forgiven — the
     *                    exponent of the next one.
     * @param lockedUntil when the latest lock ends; kept after it has, because forgiveness is
     *                    measured from it. Null when the key has never been locked.
     */
    private record State(int attempts, Instant windowStart, int locks, Instant lockedUntil) {

        boolean lockedAt(Instant now) {
            return lockedUntil != null && now.isBefore(lockedUntil);
        }
    }

    private final String name;
    private final Policy policy;
    private final Clock clock;
    private final int maxTracked;
    private final Map<K, State> states = new ConcurrentHashMap<>();

    AttemptBackoff(String name, Policy policy, Clock clock, int maxTracked) {
        this.name = name;
        this.policy = policy;
        this.clock = clock;
        this.maxTracked = maxTracked;
    }

    /**
     * One admitted or refused attempt. An admitted one carries its undo, because the caller may
     * consult a second limiter after this one and be refused there — and an attempt nothing
     * verified must not count against the account it named.
     */
    final class Ticket {

        private final K key;
        private final State before;
        private final State after;
        private final RateDecision decision;

        private Ticket(K key, State before, State after, RateDecision decision) {
            this.key = key;
            this.before = before;
            this.after = after;
            this.decision = decision;
        }

        RateDecision decision() {
            return decision;
        }

        /**
         * Puts the state back as this attempt found it — but only if nothing has moved it since.
         * If a concurrent attempt has, the count stays one higher than it should be, which errs
         * toward the lock rather than away from it.
         */
        void release() {
            if (!decision.allowed()) {
                return;
            }
            if (before == null) {
                states.remove(key, after);
            } else {
                states.replace(key, after, before);
            }
        }
    }

    Ticket acquire(K key) {
        Instant now = clock.instant();
        if (states.size() >= maxTracked && !states.containsKey(key)) {
            evictIdle(now);
        }

        // compute() is atomic per key, which is the whole point (see the class header); the
        // lambda reports what it decided through this holder.
        final class Step {
            State before;
            State after;
            Duration refusedFor;
        }
        Step step = new Step();
        states.compute(key, (ignored, held) -> {
            step.before = held;
            State current = settle(held, now);
            if (current.lockedAt(now)) {
                step.refusedFor = Duration.between(now, current.lockedUntil());
                step.after = held;
                return held;
            }
            step.after = counted(current, now);
            return step.after;
        });

        return new Ticket(key, step.before, step.after, step.refusedFor == null
                ? RateDecision.allow()
                : RateDecision.refusedFor(step.refusedFor));
    }

    /** A verified success: everything about this key is forgotten, lock history included. */
    void succeeded(K key) {
        states.remove(key);
    }

    /** Visible for testing. */
    int tracked() {
        return states.size();
    }

    /** The state as of {@code now}: a served lock and an expired window both start a new count. */
    private State settle(State held, Instant now) {
        if (held == null) {
            return new State(0, now, 0, null);
        }
        State state = held;
        if (state.lockedUntil() != null && !state.lockedAt(now)) {
            if (!now.isBefore(state.lockedUntil().plus(policy.maxLockout()))) {
                return new State(0, now, 0, null);
            }
            if (state.windowStart().isBefore(state.lockedUntil())) {
                // The attempts that caused the lock are paid for by serving it.
                state = new State(0, now, state.locks(), state.lockedUntil());
            }
        }
        if (!now.isBefore(state.windowStart().plus(policy.window()))) {
            state = new State(0, now, state.locks(), state.lockedUntil());
        }
        return state;
    }

    private State counted(State state, Instant now) {
        int attempts = state.attempts() + 1;
        if (attempts < policy.attempts()) {
            return new State(attempts, state.windowStart(), state.locks(), state.lockedUntil());
        }
        return new State(attempts, state.windowStart(), state.locks() + 1,
                now.plus(lockFor(state.locks())));
    }

    /** {@code lockout × 2^locks}, capped — computed by doubling so no exponent can overflow. */
    Duration lockFor(int locksServed) {
        Duration lock = policy.lockout();
        for (int i = 0; i < locksServed && lock.compareTo(policy.maxLockout()) < 0; i++) {
            lock = lock.multipliedBy(2);
        }
        return lock.compareTo(policy.maxLockout()) > 0 ? policy.maxLockout() : lock;
    }

    /** Drops the keys a fresh state would describe identically: nothing counted, nothing to forgive. */
    private void evictIdle(Instant now) {
        states.entrySet().removeIf(entry -> {
            State settled = settle(entry.getValue(), now);
            return settled.attempts() == 0 && settled.locks() == 0;
        });
        if (states.size() >= maxTracked) {
            log.warn("Lockout map '{}' is at its cap of {} with {} live entries after eviction — "
                            + "every entry is mid-count or locked. The cap is being exceeded rather "
                            + "than the lockout being dropped.",
                    name, maxTracked, states.size());
        }
    }
}
