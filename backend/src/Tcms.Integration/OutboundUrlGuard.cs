using System.Buffers;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using Tcms.Tenancy.Persistence;

namespace Tcms.Integration;

/// <summary>
/// Decides whether this server may connect to a URL somebody typed into a form — the Java <c>OutboundUrlGuard</c> (plan 029 D3).
/// A tracker binding's address is where every connected person's credential is sent, so the destination is refused after DNS,
/// not before: a name that looks public may answer with a cloud instance's metadata address.
/// </summary>
/// <remarks>
/// Not a complete SSRF defence: DNS may answer differently at connect time, as in the Java. Redirects are refused by the client
/// (<c>AllowAutoRedirect = false</c>), because this sees only the first URL. The marked block is mirrored by plan 030's import
/// guard, which may not reference this module.
/// </remarks>
internal sealed class OutboundUrlGuard(IOptions<OutboundOptions> options)
{
    /// <summary>Why a destination was refused, or <see cref="Allowed"/>.</summary>
    public enum Verdict
    {
        Allowed,

        /// <summary>Not a URL at all, or one with no host.</summary>
        Malformed,

        /// <summary>Anything but <c>https</c>. Plain <c>http</c> is refused, not upgraded: the credential would already be spent.</summary>
        NotHttps,

        /// <summary>The name does not resolve.</summary>
        Unresolvable,

        /// <summary>It resolves inside this network.</summary>
        PrivateDestination,
    }

    /// <summary>The characters <c>java.net.URI</c> refuses and <see cref="Uri"/> would quietly accept or convert.</summary>
    private static readonly SearchValues<char> Illegal = SearchValues.Create(" \t\r\n\\\"<>^`{}|");

    // ---- BEGIN MIRRORED SOURCE ----
    public async Task<Verdict> CheckAsync(string? url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return Verdict.Malformed;
        }

        var text = url.Trim();
        if (text.AsSpan().ContainsAny(Illegal))
        {
            return Verdict.Malformed;
        }

        // Read off the text, not off Uri: Uri reads "//host" and "/path" as file paths.
        if (!text.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
        {
            return Verdict.NotHttps;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var parsed) || string.IsNullOrEmpty(parsed.IdnHost))
        {
            return Verdict.Malformed;
        }

        if (options.Value.AllowPrivateHosts)
        {
            // The operator has said this instance talks to a private tracker, so there is nothing left to resolve for.
            return Verdict.Allowed;
        }

        IPAddress[] addresses;
        if (IPAddress.TryParse(parsed.IdnHost, out var literal))
        {
            addresses = [literal];
        }
        else
        {
            try
            {
                addresses = await ResolveAsync(parsed.IdnHost, cancellationToken);
            }
            catch (Exception unresolvable) when (unresolvable is SocketException or ArgumentException)
            {
                return Verdict.Unresolvable;
            }
        }

        // EVERY address, not the first: a name answering with one public and one private address is the cheapest way past.
        return addresses.Any(IsPrivate) ? Verdict.PrivateDestination : Verdict.Allowed;
    }

    /// <summary>Everything that is not somebody else's public server.</summary>
    private static bool IsPrivate(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
        {
            return true;
        }

        var octets = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // fc00::/7 is unique-local, which IsIPv6SiteLocal (fec0::/10) does not cover.
            return address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || (octets[0] & 0xFE) == 0xFC;
        }

        // 10/8, 172.16/12, 192.168/16, link-local 169.254/16, carrier-grade NAT 100.64/10 and multicast 224/4.
        return octets[0] == 10
            || (octets[0] == 172 && (octets[1] & 0xF0) == 16)
            || (octets[0] == 192 && octets[1] == 168)
            || (octets[0] == 169 && octets[1] == 254)
            || (octets[0] == 100 && (octets[1] & 0xC0) == 0x40)
            || (octets[0] & 0xF0) == 0xE0;
    }
    // ---- END MIRRORED SOURCE ----

    // Below the region on purpose: giving the request's connection back is not part of the address rule.
    private static async Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        await RequestConnection.ReleaseAsync();
        return await Dns.GetHostAddressesAsync(host, cancellationToken);
    }
}
