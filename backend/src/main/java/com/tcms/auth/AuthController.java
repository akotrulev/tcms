package com.tcms.auth;

import com.tcms.api.Problem;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import java.time.Duration;
import java.time.Instant;
import java.util.Optional;
import java.util.UUID;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/**
 * {@code /auth/login} and {@code /auth/logout} — matching {@code docs/specs/openapi.yaml},
 * which is the contract and was written before either side existed.
 */
@RestController
@RequestMapping("/api/v1/auth")
public class AuthController {

    private final AuthenticationService authentication;
    private final CurrentUserService currentUser;
    private final SignInGuard guard;

    public AuthController(
            AuthenticationService authentication,
            CurrentUserService currentUser,
            SignInGuard guard) {
        this.authentication = authentication;
        this.currentUser = currentUser;
        this.guard = guard;
    }

    /** @param rememberMe Boolean rather than boolean: the contract defaults it, absent is not false */
    public record LoginRequest(@NotBlank String email, @NotBlank String password, Boolean rememberMe) {
    }

    /** {@code AuthResult} in the contract. */
    public record LoginResponse(String token, Instant expiresAt, CurrentUserService.CurrentUser user) {
    }

    /**
     * Signs in — or refuses before verifying anything, with 429 and {@code Retry-After}, when
     * {@link SignInGuard} says this account, this address or the instance as a whole has failed
     * too often. Which of the three refused goes to the log, never to the caller.
     */
    @PostMapping("/login")
    public ResponseEntity<?> login(
            @Valid @RequestBody LoginRequest request, HttpServletRequest http) {

        String route = http.getRequestURI();
        SignInGuard.Admission admission = guard.admit(request.email(), ClientAddress.keyOf(http));
        if (admission instanceof SignInGuard.Refused refused) {
            AbuseLog.rateLimited(http, route, request.email(), refused.limit(),
                    refused.retryAfter());
            return tooManyAttempts(refused.retryAfter());
        }
        SignInGuard.Pass pass = ((SignInGuard.Admitted) admission).pass();

        Optional<AuthenticationService.Authenticated> result = authentication.authenticate(
                request.email(), request.password(), Boolean.TRUE.equals(request.rememberMe()));

        if (result.isEmpty()) {
            AbuseLog.authFailed(http, route, request.email(), "bad_credentials");
            // No body. Any detail here — "no such account", "wrong password", "not yet
            // activated" — turns the form into a directory of who exists on this instance,
            // and email is unique instance-wide, so that directory spans every client.
            return ResponseEntity.status(HttpStatus.UNAUTHORIZED).build();
        }
        pass.succeeded();

        AuthenticationService.Authenticated authenticated = result.get();
        UUID companyId = authenticated.companyId().orElse(null);
        return ResponseEntity.ok(new LoginResponse(
                authenticated.session().token(),
                authenticated.session().expiresAt(),
                currentUser.describe(authenticated.userId(), companyId)));
    }

    /**
     * The same sentence for every bound, so the response cannot say whether it was the account,
     * the address or the instance — and because the account key is the address as typed, a lock
     * looks identical whether or not anybody has that address here.
     */
    private static ResponseEntity<Problem> tooManyAttempts(Duration retryAfter) {
        long seconds = retryAfter.toSeconds();
        String wait = seconds < 120
                ? seconds + " second" + (seconds == 1 ? "" : "s")
                : ((seconds + 59) / 60) + " minutes";
        // The constructor rather than the builder: body, headers and status in one call.
        // ErrorBodyPolicyTest reads handler source for a bodied status not followed directly by
        // `.body(`, and the builder would need `.header(...)` calls in between.
        HttpHeaders headers = new HttpHeaders();
        headers.set(HttpHeaders.RETRY_AFTER, Long.toString(seconds));
        headers.setContentType(MediaType.APPLICATION_PROBLEM_JSON);
        return new ResponseEntity<>(
                Problem.tooManyRequests("Too many sign-in attempts. Wait " + wait
                        + " and try again."),
                headers, HttpStatus.TOO_MANY_REQUESTS);
    }

    /**
     * Ends the session <em>as far as this endpoint can</em>, which is honestly not very far.
     *
     * <p>The token is stateless: nothing server-side is holding the session, so there is
     * nothing here to invalidate. The client discards it and stops sending it. Returning 204
     * and pretending otherwise would be worse than saying so — a caller who believes a
     * leaked token was revoked by a logout will not rotate anything.
     *
     * <p>Real revocation needs either a short-lived access token with a refresh flow, or a
     * {@code jti} denylist. {@link SessionTokens} already stamps a {@code jti} so the second
     * is possible later; both belong with the grant-claims work, where the TTL comes down.
     * Until then the immediate lever is {@code pv}: bumping it invalidates every session for
     * that account at once.
     */
    @PostMapping("/logout")
    public ResponseEntity<Void> logout() {
        return ResponseEntity.noContent().build();
    }
}
