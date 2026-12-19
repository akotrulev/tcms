using System.Net;

namespace Tcms.Integration;

/// <summary>
/// The two named clients and the Java's limits (plan 029 D2). No resilience pipeline and no retry: a retried webhook post
/// posts the message twice, a notification is retried by the outbox, and a failed tracker read renders "unavailable".
/// </summary>
internal static class OutboundHttp
{
    public const string Tracker = "tracker";

    public const string Webhook = "webhook";

    public const int MaxTrackerResponseBytes = 1024 * 1024;

    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Redirects off: following one relocates the credential to wherever it names, past the guard.</summary>
    public static SocketsHttpHandler Handler(bool followRedirects) => new()
    {
        ConnectTimeout = ConnectTimeout,
        AllowAutoRedirect = followRedirects,
        AutomaticDecompression = DecompressionMethods.All,
    };
}
