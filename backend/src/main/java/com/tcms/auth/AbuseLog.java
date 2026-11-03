package com.tcms.auth;

import jakarta.servlet.http.HttpServletRequest;
import java.time.Duration;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.slf4j.spi.LoggingEventBuilder;

/**
 * One line per refusal and per failed authentication, in one shape, under one logger
 * ({@code com.tcms.auth.abuse}) — so that "who is hammering this instance" is a single
 * {@code grep} over the journal rather than a reading of five different sentences.
 *
 * <p>The fields travel twice: as SLF4J key-values, which a structured encoder emits as fields, and
 * in the message as {@code key=value} pairs, because the console encoder in use today prints the
 * message and drops the key-values. Either reader finds them.
 *
 * <pre>
 * event=rate_limited method=POST route=/api/v1/auth/login account=a@b.test client_ip=203.0.113.9 limit=account retry_after_s=900
 * event=auth_failed method=POST route=/api/v1/auth/login account=a@b.test client_ip=unknown reason=bad_credentials
 * </pre>
 *
 * <p><strong>Every value is a stranger's input</strong> and is flattened before it is written: no
 * control characters (a newline would forge a second log line), no whitespace or quotes (they
 * would forge a field), and a bounded length. The route is the request URI without its query
 * string, and the caller passes a template instead wherever the path itself carries a secret — an
 * invitation token in a path is a credential.
 */
final class AbuseLog {

    private static final Logger log = LoggerFactory.getLogger("com.tcms.auth.abuse");

    private static final int MAX_VALUE = 254;

    private AbuseLog() {
    }

    static void rateLimited(
            HttpServletRequest request, String route, String account, String limit,
            Duration retryAfter) {
        emit(log.atWarn(), "rate_limited", request, route, account)
                .addKeyValue("limit", limit)
                .addKeyValue("retry_after_s", retryAfter.toSeconds())
                .log("event=rate_limited method={} route={} account={} client_ip={} limit={} "
                                + "retry_after_s={}",
                        request.getMethod(), clean(route), clean(account),
                        ClientAddress.describe(request), limit, retryAfter.toSeconds());
    }

    static void authFailed(
            HttpServletRequest request, String route, String account, String reason) {
        emit(log.atInfo(), "auth_failed", request, route, account)
                .addKeyValue("reason", reason)
                .log("event=auth_failed method={} route={} account={} client_ip={} reason={}",
                        request.getMethod(), clean(route), clean(account),
                        ClientAddress.describe(request), reason);
    }

    private static LoggingEventBuilder emit(
            LoggingEventBuilder event, String name, HttpServletRequest request, String route,
            String account) {
        return event.addKeyValue("event", name)
                .addKeyValue("method", request.getMethod())
                .addKeyValue("route", clean(route))
                .addKeyValue("account", clean(account))
                .addKeyValue("client_ip", ClientAddress.describe(request));
    }

    static String clean(String value) {
        if (value == null || value.isEmpty()) {
            return "-";
        }
        String bounded = value.length() > MAX_VALUE ? value.substring(0, MAX_VALUE) : value;
        StringBuilder out = new StringBuilder(bounded.length());
        for (int i = 0; i < bounded.length(); i++) {
            char c = bounded.charAt(i);
            out.append(Character.isISOControl(c) || Character.isWhitespace(c) || c == '"'
                    ? '_'
                    : c);
        }
        return out.toString();
    }
}
