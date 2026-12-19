using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The one way to a source system — the Java <c>ImportHttp</c>: the destination guard on every composed URL, then the named
/// client (no redirects, no retries, the configured read timeout, 4 MiB). Any answer that is not a readable 2xx is one
/// <see cref="ImportSourceUnavailableException"/>, whose message quotes neither the URL nor the credential.
/// </summary>
internal sealed class ImportHttp(IHttpClientFactory clients, ImportUrlGuard guard)
{
    public const string ClientName = "tracker-import";

    public const int MaxResponseBytes = 4 * 1024 * 1024;

    private const string DidNotAnswer = "The source system did not answer as expected.";

    private const string TooLarge =
        "The source system's answer was larger than this product will read. Import a smaller project, or ask the source's "
        + "administrator about the page size it is serving.";

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Redirects off: following one relocates the person's token to wherever it names, past the guard.</summary>
    public static SocketsHttpHandler Handler() => new()
    {
        ConnectTimeout = ConnectTimeout,
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
    };

    /// <param name="unreadable">What to say when the answer is not JSON.</param>
    /// <exception cref="ImportUrlRefusedException">The guard refused the address; nothing was sent.</exception>
    /// <exception cref="ImportSourceUnavailableException">Every failure after that.</exception>
    public Task<JsonElement> GetAsync(
        string url, AuthenticationHeaderValue authorization, string unreadable, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Get, url, authorization, json: null, unreadable, cancellationToken);

    /// <inheritdoc cref="GetAsync"/>
    public Task<JsonElement> PostAsync(
        string url, AuthenticationHeaderValue authorization, string json, string unreadable, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, url, authorization, json, unreadable, cancellationToken);

    private async Task<JsonElement> SendAsync(
        HttpMethod method,
        string url,
        AuthenticationHeaderValue authorization,
        string? json,
        string unreadable,
        CancellationToken cancellationToken)
    {
        var verdict = await guard.CheckAsync(url, cancellationToken);
        if (verdict != ImportUrlGuard.Verdict.Allowed)
        {
            throw ImportUrlRefusedException.ForUrl(url, verdict);
        }

        try
        {
            using var request = new HttpRequestMessage(method, new Uri(url, UriKind.Absolute));
            request.Headers.Authorization = authorization;
            request.Headers.Accept.ParseAdd("application/json");
            request.Content = json is null ? null : new StringContent(json, Encoding.UTF8, "application/json");
            using var client = clients.CreateClient(ClientName);
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new ImportSourceUnavailableException(DidNotAnswer);
            }

            return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsByteArrayAsync(cancellationToken));
        }
        catch (HttpRequestException tooLarge) when (tooLarge.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new ImportSourceUnavailableException(TooLarge, tooLarge);
        }
        catch (HttpRequestException failure)
        {
            throw new ImportSourceUnavailableException(DidNotAnswer, failure);
        }
        catch (OperationCanceledException timeout) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ImportSourceUnavailableException(DidNotAnswer, timeout);
        }
        catch (JsonException notJson)
        {
            throw new ImportSourceUnavailableException(unreadable, notJson);
        }
    }
}
