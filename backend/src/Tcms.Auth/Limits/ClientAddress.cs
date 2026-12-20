using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Tcms.Auth.Limits;

/// <summary>
/// The caller's address — when the request actually carries a client's (the Java <c>ClientAddress</c>). Read from the
/// connection only (<c>HttpContext.Connection.RemoteIpAddress</c>), never from a header: whatever forwards to this process
/// decides what that is. A loopback, link-local, site-local or wildcard address is a hop, not a client — keyed on, it would
/// be one shared counter a stranger fills for everybody — so it reads as <em>unknown</em> and the per-address limits stand
/// aside. IPv6 is keyed by its /64, which one subscriber is routinely handed whole.
/// </summary>
/// <remarks>
/// The Java parsed the address from a string by hand so a hostname was never resolved; here the framework hands over a
/// parsed <see cref="IPAddress"/>, so there is no string to resolve. An IPv4 address mapped into IPv6 (a dual-stack socket)
/// is read as the IPv4 address it is.
/// </remarks>
internal static class ClientAddress
{
    public const string Unknown = "unknown";

    /// <summary>The key a per-address limit counts against, or null when the address is not a client's.</summary>
    public static string? KeyOf(IPAddress? remote) => Client(remote) is { } address ? Key(address) : null;

    /// <summary>The address as a log line shows it: the literal, or <see cref="Unknown"/>.</summary>
    public static string Describe(IPAddress? remote) => Client(remote)?.ToString() ?? Unknown;

    private static IPAddress? Client(IPAddress? remote)
    {
        if (remote is null)
        {
            return null;
        }

        var address = remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote;
        return IPAddress.IsLoopback(address) || IsWildcard(address) || IsLinkLocal(address) || IsSiteLocal(address)
            ? null
            : address;
    }

    private static string Key(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        var prefix = new StringBuilder();
        for (var i = 0; i < 8; i += 2)
        {
            prefix.Append(((bytes[i] << 8) | bytes[i + 1]).ToString("x", CultureInfo.InvariantCulture)).Append(':');
        }

        return prefix.Append(":/64").ToString();
    }

    private static bool IsWildcard(IPAddress address) =>
        address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any);

    private static bool IsLinkLocal(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork
            ? address.GetAddressBytes() is [169, 254, ..]
            : address.IsIPv6LinkLocal;

    private static bool IsSiteLocal(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork
            ? address.GetAddressBytes() switch
            {
                [10, ..] => true,
                [172, var second, ..] => second is >= 16 and <= 31,
                [192, 168, ..] => true,
                _ => false,
            }
            : address.IsIPv6SiteLocal;
}
