package com.tcms.auth;

import java.time.Clock;
import java.time.Duration;
import java.util.Locale;
import java.util.Optional;
import org.springframework.stereotype.Component;

/**
 * Whether a local sign-in may be verified at all — three bounds, checked before any password is
 * hashed, so a refusal costs no bcrypt.
 *
 * <ol>
 *   <li><strong>Per address</strong>, when there is one ({@link ClientAddress}): one source cannot
 *       sweep many accounts. Absent until PROXY protocol reaches Caddy, and harmless while it is —
 *       the layer stands aside rather than becoming a shared counter.</li>
 *   <li><strong>Global</strong>: a ceiling on failed sign-ins per minute across every account.
 *       Credential stuffing tries each account a few times, which no per-account count ever sees;
 *       this does, and past it everybody waits — the run is slowed to the ceiling instead of
 *       finishing. A success hands its slot back, so the ceiling counts failures.</li>
 *   <li><strong>Per account</strong>, keyed on the address as typed: five attempts in fifteen
 *       minutes lock it for fifteen, doubling to a 24-hour cap ({@link AttemptBackoff}).</li>
 * </ol>
 *
 * <p>Each counts an attempt when it <em>starts</em> (see {@link AttemptBackoff} for why), and a
 * later layer's refusal hands the earlier layers their attempt back — nothing was verified.
 *
 * <h2><s>Silent, per address</s> → 429 with Retry-After, per account (2026-11-03)</h2>
 *
 * <p><s>005 S10 made the lockout per address and silent: a locked address got the bodiless 401 a
 * wrong password gets, so a guesser had no progress bar.</s> Superseded when Funnel put the login
 * on the internet. Behind a raw TCP forward every visitor shared one address, so the per-address
 * lockout was in fact a <strong>global</strong> one — ten wrong passwords from anybody locked
 * everybody out, silently, for fifteen minutes — and with the address gone, the account is the
 * only key a stranger does not choose for each request. A silent lock on an account would leave
 * its owner unable to tell a lock from a forgotten password, so it answers 429 with
 * {@code Retry-After}.
 *
 * <p>What that does not give away: the key is the <em>submitted</em> address, counted whether or
 * not an account exists, so a 429 says nothing about who has an account here — an unknown address
 * locks exactly like a known one. A wrong password still gets the same bodiless 401 an unknown
 * address gets. The objection 005 raised to per-account keys — anybody can lock a colleague out —
 * is real and is bounded rather than denied: see {@link AttemptBackoff}'s header.
 */
@Component
public class SignInGuard {

    /** Longer than any address RFC 5321 allows, so a key can only be bounded, never confused. */
    private static final int MAX_ACCOUNT_KEY = 320;

    /** A sign-in the guard admitted; the caller reports a success, and a failure needs no report. */
    public interface Pass {
        void succeeded();
    }

    public sealed interface Admission {
    }

    public record Admitted(Pass pass) implements Admission {
    }

    /** @param limit which bound refused — for the log line, never for the response */
    public record Refused(Duration retryAfter, String limit) implements Admission {
    }

    private final RateLimitProperties limits;
    private final Clock clock;
    private final AttemptBackoff<String> accounts;
    private final AttemptBackoff<String> addresses;
    private final GcraBucket failures;

    public SignInGuard(
            RateLimitProperties limits, UnauthenticatedLimitProperties unauthenticated, Clock clock) {
        this.limits = limits;
        this.clock = clock;
        this.accounts = new AttemptBackoff<>("sign-in account", new AttemptBackoff.Policy(
                unauthenticated.accountAttempts(), unauthenticated.accountWindow(),
                unauthenticated.accountLockout(), unauthenticated.maxLockout()),
                clock, unauthenticated.maxTrackedKeys());
        this.addresses = new AttemptBackoff<>("sign-in address", new AttemptBackoff.Policy(
                limits.signInAttempts(), limits.signInLockout(),
                min(limits.signInLockout(), unauthenticated.maxLockout()),
                unauthenticated.maxLockout()),
                clock, unauthenticated.maxTrackedKeys());
        this.failures = new GcraBucket(
                unauthenticated.failedSignInBurst(), unauthenticated.failedSignInsPerMinute());
    }

    /**
     * @param email       the address as submitted — normalised here, and never looked up
     * @param addressKey  {@link ClientAddress#keyOf}, empty when the request carries no client
     */
    public Admission admit(String email, Optional<String> addressKey) {
        if (!limits.enabled()) {
            return new Admitted(() -> { });
        }

        Optional<AttemptBackoff<String>.Ticket> address = addressKey.map(addresses::acquire);
        if (address.isPresent() && !address.get().decision().allowed()) {
            return new Refused(address.get().decision().retryAfter(), "address");
        }

        RateDecision ceiling = failures.spend(clock.instant().toEpochMilli());
        if (!ceiling.allowed()) {
            address.ifPresent(ticket -> ticket.release());
            return new Refused(ceiling.retryAfter(), "global");
        }

        String accountKey = accountKey(email);
        AttemptBackoff<String>.Ticket account = accounts.acquire(accountKey);
        if (!account.decision().allowed()) {
            failures.refund();
            address.ifPresent(ticket -> ticket.release());
            return new Refused(account.decision().retryAfter(), "account");
        }

        return new Admitted(() -> {
            // The ceiling counts failures, so a success returns its slot. The address keeps the
            // earlier failures it saw — a stuffing list with one good pair in it must not wipe
            // its own source's count — and only this attempt is handed back.
            failures.refund();
            address.ifPresent(ticket -> ticket.release());
            accounts.succeeded(accountKey);
        });
    }

    static String accountKey(String email) {
        String key = email == null ? "" : email.trim().toLowerCase(Locale.ROOT);
        return key.length() > MAX_ACCOUNT_KEY ? key.substring(0, MAX_ACCOUNT_KEY) : key;
    }

    private static Duration min(Duration a, Duration b) {
        return a.compareTo(b) <= 0 ? a : b;
    }
}
