using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Tcms.Server.Verbs;

/// <summary>
/// <c>health [--url=&lt;url&gt;]</c>, what the image's <c>HEALTHCHECK</c> runs because the runtime image has neither
/// curl nor wget (plan 033 D4): one <c>GET</c> of the readiness group of the server in this container.
/// </summary>
/// <remarks>
/// <para>It builds no host and emits no telemetry: it runs every 30 seconds.</para>
/// <para>Exit codes: <c>0</c> the answer is 200 with <c>"status":"UP"</c>; <c>1</c> anything else; <c>2</c> a usage
/// error. A failure writes one line to the error stream, success writes nothing.</para>
/// </remarks>
public sealed class HealthVerb(HttpMessageHandler handler, string? httpPorts, TimeProvider timeProvider, TextWriter error)
{
    public const string Name = "health";

    public const int UpExitCode = 0;

    public const int DownExitCode = 1;

    public const int UsageExitCode = 2;

    private const string UrlOption = "--url=";

    private const int DefaultPort = 8080;

    /// <summary>Below the probe's own 5 seconds, so that the line saying why is written before Docker gives up.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The handler the verb probes with: no proxy from the environment between it and the loopback address, and a
    /// redirect is an answer that is not <c>UP</c>, never followed.
    /// </summary>
    public static SocketsHttpHandler CreateHandler() => new() { UseProxy = false, AllowAutoRedirect = false };

    public async Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (Target(arguments) is not { } url)
        {
            await error.WriteLineAsync("Usage: health [--url=<http or https url>]");
            return UsageExitCode;
        }

        if (await FailureAsync(url, cancellationToken) is not { } failure)
        {
            return UpExitCode;
        }

        await error.WriteLineAsync($"health: {url.GetComponents(UriComponents.HttpRequestUrl, UriFormat.UriEscaped)} {failure}");
        return DownExitCode;
    }

    private Uri? Target(IReadOnlyList<string> arguments) => arguments switch
    {
        [] => new Uri(string.Create(CultureInfo.InvariantCulture, $"http://127.0.0.1:{Port()}{HealthEndpoint.ReadinessPath}")),
        [var option] when option.StartsWith(UrlOption, StringComparison.Ordinal) => HttpUrl(option[UrlOption.Length..]),
        _ => null,
    };

    private static Uri? HttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
            ? url
            : null;

    /// <summary>The first port of <c>ASPNETCORE_HTTP_PORTS</c>, which is a <c>;</c>-separated list.</summary>
    private int Port()
    {
        var first = httpPorts?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        return ushort.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port > 0
            ? port
            : DefaultPort;
    }

    /// <returns>Why the server is not up, or null when it is.</returns>
    private async Task<string?> FailureAsync(Uri url, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(Timeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        try
        {
            using var response = await invoker.SendAsync(request, linked.Token);
            await using var body = await response.Content.ReadAsStreamAsync(linked.Token);
            using var document = await JsonDocument.ParseAsync(body, cancellationToken: linked.Token);
            return response.StatusCode == HttpStatusCode.OK && IsUp(document.RootElement)
                ? null
                : string.Create(CultureInfo.InvariantCulture, $"answered {(int)response.StatusCode} without being UP.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return string.Create(CultureInfo.InvariantCulture, $"did not answer within {Timeout.TotalSeconds} s.");
        }
        catch (JsonException)
        {
            return "answered a body that is not JSON.";
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            return $"failed: {exception.Message}";
        }
    }

    private static bool IsUp(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object
        && body.TryGetProperty("status", out var status)
        && status.ValueKind == JsonValueKind.String
        && status.ValueEquals("UP");
}
