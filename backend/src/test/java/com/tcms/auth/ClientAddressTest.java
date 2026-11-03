package com.tcms.auth;

import static org.assertj.core.api.Assertions.assertThat;

import java.util.Optional;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.NullAndEmptySource;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.mock.web.MockHttpServletRequest;

@DisplayName("ClientAddress — a real client's address, or unknown")
class ClientAddressTest {

    private static Optional<String> keyFor(String remoteAddr) {
        MockHttpServletRequest request = new MockHttpServletRequest();
        request.setRemoteAddr(remoteAddr);
        return ClientAddress.keyOf(request);
    }

    @ParameterizedTest(name = "[{index}] {0}")
    @ValueSource(strings = {
            "127.0.0.1",        // Caddy without PROXY protocol: every visitor
            "::1",
            "172.28.0.1",       // the compose network's gateway
            "10.1.2.3",
            "192.168.1.50",
            "169.254.1.1",
            "fe80::1",
            "0.0.0.0",
    })
    @DisplayName("an internal hop is not a client, so the per-address limits stand aside")
    void internalAddressesAreUnknown(String address) {
        assertThat(keyFor(address)).isEmpty();
    }

    @ParameterizedTest(name = "[{index}] {0}")
    @NullAndEmptySource
    @ValueSource(strings = {
            "example.com",      // a hostname must never be resolved
            "cafe.bad",         // hex letters and a dot: still not a literal
            "999.1.1.1",
            "1.2.3",
            "g::1",
            "fe80::1%eth0",
            "1.2.3.4, 5.6.7.8",
    })
    @DisplayName("anything that is not an address literal is unknown — and is never looked up")
    void garbageIsUnknown(String address) {
        assertThat(keyFor(address)).isEmpty();
    }

    @Test
    @DisplayName("a public IPv4 address is its own key; a tailnet address counts as a client")
    void publicIpv4() {
        assertThat(keyFor("203.0.113.9")).contains("203.0.113.9");
        assertThat(keyFor("100.98.1.2")).contains("100.98.1.2");
    }

    @Test
    @DisplayName("IPv6 is keyed by its /64, so rotating the interface id buys nothing")
    void ipv6ByPrefix() {
        assertThat(keyFor("2001:db8:1:2::1")).contains("2001:db8:1:2::/64");
        assertThat(keyFor("[2001:db8:1:2:aaaa:bbbb:cccc:dddd]")).contains("2001:db8:1:2::/64");
        assertThat(keyFor("2001:db8:1:3::1")).contains("2001:db8:1:3::/64");
    }

    @Test
    @DisplayName("the log says 'unknown' rather than an address that is not the client's")
    void describe() {
        MockHttpServletRequest request = new MockHttpServletRequest();
        request.setRemoteAddr("127.0.0.1");
        assertThat(ClientAddress.describe(request)).isEqualTo("unknown");
        request.setRemoteAddr("203.0.113.9");
        assertThat(ClientAddress.describe(request)).isEqualTo("203.0.113.9");
    }
}
