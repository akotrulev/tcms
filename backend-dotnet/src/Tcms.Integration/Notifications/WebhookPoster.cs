using System.Text;
using Microsoft.Extensions.Logging;
using Tcms.Integration.Tracker;

namespace Tcms.Integration.Notifications;

/// <summary>
/// The one post to a channel's webhook, over the <c>webhook</c> client — the Java <c>WebhookPoster</c>. A destination the tracker
/// guard would refuse is warned about and posted to anyway (plan 029 D3): an operator's own chat server is often on a private
/// network, and the URL was typed by somebody holding <c>integration:manage</c>.
/// </summary>
internal sealed partial class WebhookPoster(IHttpClientFactory clients, OutboundUrlGuard guard, ILogger<WebhookPoster> logger)
{
    private const int MaxQuotedBody = 500;

    /// <exception cref="WebhookDeliveryException">No answer, a non-2xx one, or a URL no request can be made of.</exception>
    public async Task PostAsync(string url, string body, CancellationToken cancellationToken)
    {
        var verdict = await guard.CheckAsync(url, cancellationToken);
        if (verdict != OutboundUrlGuard.Verdict.Allowed)
        {
            var name = TrackerClient.Name(verdict);
            IntegrationTelemetry.OutboundRefused.Add(1, new KeyValuePair<string, object?>("verdict", name));
            LogGuardWouldRefuse(name);
        }

        try
        {
            using var client = clients.CreateClient(OutboundHttp.Webhook);
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(new Uri(url, UriKind.Absolute), content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var answer = await response.Content.ReadAsStringAsync(cancellationToken);
                throw Failure(url, $"answered {(int)response.StatusCode}: {answer[..Math.Min(answer.Length, MaxQuotedBody)]}");
            }
        }
        catch (Exception failure) when (failure is HttpRequestException or UriFormatException or InvalidOperationException
            or NotSupportedException || (failure is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw Failure(url, $"failed: {failure.Message}", failure);
        }
    }

    private static WebhookDeliveryException Failure(string url, string what, Exception? inner = null) =>
        new(SecretRedaction.Apply($"POST {url} {what}", url), inner);

    [LoggerMessage(Level = LogLevel.Warning, Message =
        "A notification channel posts to a destination this instance would refuse under tracker rules ({Verdict}). Delivery proceeds")]
    private partial void LogGuardWouldRefuse(string verdict);
}
