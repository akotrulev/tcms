package com.tcms.auth;

import jakarta.servlet.http.HttpServletRequest;
import java.net.Inet6Address;
import java.net.InetAddress;
import java.net.UnknownHostException;
import java.util.Optional;
import java.util.regex.Pattern;

/**
 * The caller's address — when the request actually carries one.
 *
 * <h2>Where it comes from, and when it is not a client at all</h2>
 *
 * <p>In production {@code server.forward-headers-strategy: framework} makes
 * {@code getRemoteAddr()} the {@code X-Forwarded-For} Caddy writes, and Caddy writes the address
 * of whoever connected to it. On {@code shanks} that is tailscaled's raw TCP forward, so
 * <strong>unless the forward speaks PROXY protocol, every visitor is {@code 127.0.0.1}</strong>
 * ({@code deploy/shanks/Caddyfile} explains the listener wrapper that changes this). Directly
 * against the container — local compose, the probes — it is the Docker bridge gateway. Neither is a
 * client; keyed on as one, they are a single shared counter that one stranger can fill for
 * everybody. So a loopback, link-local, site-local or wildcard address reads as
 * <strong>unknown</strong>, and the per-address limits stand aside rather than turning into a
 * global lock. Once PROXY protocol is in place the same code sees real addresses and engages with
 * no configuration change.
 *
 * <h2>Parsed without ever touching DNS</h2>
 *
 * <p>{@code InetAddress.getByName} resolves anything it does not recognise as a literal, and with
 * a forwarded header the input is ultimately a stranger's. IPv4 is parsed here by hand; IPv6 is
 * handed over in brackets, which makes the JDK treat it as a literal or throw.
 *
 * <h2>IPv6 is keyed by its /64</h2>
 *
 * <p>One subscriber is routinely handed a whole /64, so a per-address limit keyed on the full
 * address is a limit the caller resets by changing the last 64 bits.
 */
final class ClientAddress {

    static final String UNKNOWN = "unknown";

    private static final Pattern IPV4 = Pattern.compile("\\d{1,3}(\\.\\d{1,3}){3}");
    private static final Pattern IPV6 = Pattern.compile("[0-9A-Fa-f:.]+");

    private ClientAddress() {
    }

    /** The key a per-address limit counts against, or empty when the address is not a client's. */
    static Optional<String> keyOf(HttpServletRequest request) {
        return clientAddress(request.getRemoteAddr()).map(ClientAddress::key);
    }

    /** The address as it should appear in a log line: the literal, or {@value #UNKNOWN}. */
    static String describe(HttpServletRequest request) {
        return clientAddress(request.getRemoteAddr())
                .map(InetAddress::getHostAddress)
                .orElse(UNKNOWN);
    }

    static Optional<InetAddress> clientAddress(String raw) {
        return literal(raw).filter(address -> !address.isLoopbackAddress()
                && !address.isAnyLocalAddress()
                && !address.isLinkLocalAddress()
                && !address.isSiteLocalAddress());
    }

    static String key(InetAddress address) {
        if (!(address instanceof Inet6Address)) {
            return address.getHostAddress();
        }
        byte[] bytes = address.getAddress();
        StringBuilder prefix = new StringBuilder();
        for (int i = 0; i < 8; i += 2) {
            prefix.append(Integer.toHexString(((bytes[i] & 0xff) << 8) | (bytes[i + 1] & 0xff)))
                    .append(':');
        }
        return prefix.append(":/64").toString();
    }

    private static Optional<InetAddress> literal(String raw) {
        if (raw == null || raw.isEmpty() || raw.length() > 64) {
            return Optional.empty();
        }
        String text = raw.startsWith("[") && raw.endsWith("]")
                ? raw.substring(1, raw.length() - 1)
                : raw;
        try {
            if (IPV4.matcher(text).matches()) {
                return ipv4(text);
            }
            if (text.indexOf(':') >= 0 && IPV6.matcher(text).matches()) {
                return Optional.of(InetAddress.getByName("[" + text + "]"));
            }
        } catch (UnknownHostException notALiteral) {
            return Optional.empty();
        }
        return Optional.empty();
    }

    private static Optional<InetAddress> ipv4(String text) throws UnknownHostException {
        String[] parts = text.split("\\.");
        byte[] bytes = new byte[4];
        for (int i = 0; i < 4; i++) {
            int octet = Integer.parseInt(parts[i]);
            if (octet > 255) {
                return Optional.empty();
            }
            bytes[i] = (byte) octet;
        }
        return Optional.of(InetAddress.getByAddress(bytes));
    }
}
