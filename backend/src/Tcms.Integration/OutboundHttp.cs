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

    public const int MaxResponseBytes = 1024 * 1024;

    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Redirects off: following one relocates the credential to wherever it names, past the guard.</summary>
    public static SocketsHttpHandler Handler(bool followRedirects) => new()
    {
        ConnectTimeout = ConnectTimeout,
        AllowAutoRedirect = followRedirects,
        AutomaticDecompression = DecompressionMethods.All,
    };

    /// <summary>
    /// The webhook's handler: redirects followed, as the Java's client did, and no trace context. A null propagator leaves the
    /// runtime's <c>DiagnosticsHandler</c> out, so no client span exists to carry the URL, whose path is the credential.
    /// </summary>
    public static SocketsHttpHandler WebhookHandler()
    {
        var handler = Handler(followRedirects: true);
        handler.ActivityHeadersPropagator = null;
        return handler;
    }
}
