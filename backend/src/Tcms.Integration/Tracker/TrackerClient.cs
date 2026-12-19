using System.Text.Json;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>
/// The one way to a tracker — the Java <c>TrackerClient</c>: the destination guard on every call, then the named
/// <c>tracker</c> client (no redirects, no retries, 10 s, 1 MiB).
/// </summary>
internal sealed partial class TrackerClient(IHttpClientFactory clients, OutboundUrlGuard guard, ILogger<TrackerClient> logger)
{
    /// <summary>The most of a tracker's error body that is kept: enough for the field it names.</summary>
    private const int MaxQuotedBody = 500;

    public async Task<JsonElement> SendAsync(
        TrackerCredential credential,
        string operation,
        HttpMethod method,
        string url,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        var provider = ProviderName(credential.Provider);
        using var span = TrackerCallTrace.Start(provider, operation);
        using var request = new HttpRequestMessage(method, (Uri?)null) { Content = content };
        var verdict = await guard.CheckAsync(url, cancellationToken);
        if (verdict != OutboundUrlGuard.Verdict.Allowed)
        {
            IntegrationTelemetry.OutboundRefused.Add(1, new KeyValuePair<string, object?>("verdict", Name(verdict)));
            TrackerCallTrace.End(span, provider, TrackerCallTrace.Refused);
            LogRefused(Name(verdict), provider);
            throw new TrackerUnavailableException(
                $"This instance will not connect to {HostOf(url)} ({Name(verdict).ToUpperInvariant()}).");
        }

        var outcome = TrackerCallTrace.Unavailable;
        try
        {
            request.RequestUri = new Uri(url, UriKind.Absolute);
            request.Headers.Authorization = TrackerAuthHeader.Of(credential);
            request.Headers.Accept.ParseAdd("application/json");
            using var client = clients.CreateClient(OutboundHttp.Tracker);
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var said = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new TrackerUnavailableException(Refusal(response, method, url, said, credential.Secret));
            }

            var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var answer = JsonSerializer.Deserialize<JsonElement>(body.Length == 0 ? "{}"u8 : body);
            outcome = TrackerCallTrace.Ok;
            return answer;
        }
        catch (HttpRequestException tooLarge) when (tooLarge.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new TrackerUnavailableException("The tracker's answer was larger than this product will read.", tooLarge);
        }
        catch (HttpRequestException failure)
        {
            throw new TrackerUnavailableException(SecretRedaction.Apply(failure.Message, credential.Secret), failure);
        }
        catch (OperationCanceledException timeout) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TrackerUnavailableException("The tracker did not answer in time.", timeout);
        }
        catch (JsonException unreadable)
        {
            throw new TrackerUnavailableException("The tracker's answer was not JSON this product could read.", unreadable);
        }
        finally
        {
            TrackerCallTrace.End(span, provider, outcome);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbound guard refused a tracker destination: {Verdict} (provider {Provider})")]
    private partial void LogRefused(string verdict, string provider);

    /// <summary>
    /// The Java client's words: the status, the request and what the tracker said — which is where it names the field it wants.
    /// The body is redacted before it is cut, so no half of a token survives the cut.
    /// </summary>
    private static string Refusal(HttpResponseMessage response, HttpMethod method, string url, string body, string secret)
    {
        var preface = SecretRedaction.Apply(
            $"{(int)response.StatusCode} {response.ReasonPhrase} on {method} request for \"{url}\": ", secret);
        if (body.Length == 0)
        {
            return preface + "[no body]";
        }

        var said = SecretRedaction.Apply(body, secret);
        return $"{preface}\"{(said.Length > MaxQuotedBody ? said[..MaxQuotedBody] + "…" : said)}\"";
    }

    private static string ProviderName(TrackerProvider provider) => provider switch
    {
        TrackerProvider.JIRA_CLOUD => "jira_cloud",
        TrackerProvider.JIRA_DC => "jira_dc",
        TrackerProvider.AZURE_DEVOPS => "azure_devops",
        _ => throw new InvalidOperationException($"No telemetry name for {provider}."),
    };

    /// <summary>A verdict as the metric spells it; upper-cased, it is the Java's word in the message.</summary>
    internal static string Name(OutboundUrlGuard.Verdict verdict) => verdict switch
    {
        OutboundUrlGuard.Verdict.Malformed => "malformed",
        OutboundUrlGuard.Verdict.NotHttps => "not_https",
        OutboundUrlGuard.Verdict.Unresolvable => "unresolvable",
        OutboundUrlGuard.Verdict.PrivateDestination => "private_destination",
        _ => "allowed",
    };

    /// <summary>The host only: a path or a query may carry what somebody typed.</summary>
    private static string HostOf(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Host.Length > 0 ? parsed.Host : "that address";
}
