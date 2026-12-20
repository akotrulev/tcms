using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Tcms.Http.Telemetry;

/// <summary>
/// The one line a started host writes about export (plan 033 §6): <c>telemetry export on
/// (&lt;scheme&gt;://&lt;host&gt;:&lt;port&gt;)</c> or <c>telemetry export off</c>. An operator who set the endpoint in an
/// env file can see from <c>docker logs</c> whether it arrived. A verb never starts its host, so it writes none.
/// </summary>
/// <remarks>
/// Only the scheme, host and port are ever written. The endpoint's user info, path and query can carry a credential, and
/// <c>OTEL_EXPORTER_OTLP_HEADERS</c> is one, so none of them is read into the line. A value that is not an
/// <c>http</c> or <c>https</c> URL is not echoed either.
/// </remarks>
/// <param name="endpoint">
/// <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> as <c>AddTcmsTelemetry()</c> read it when it decided whether to export.
/// </param>
internal sealed partial class TelemetryExportAnnouncement(string? endpoint, ILogger<TelemetryExportAnnouncement> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            LogOff();
        }
        else if (Uri.TryCreate(endpoint, UriKind.Absolute, out var url)
            && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
        {
            LogOn(url.GetComponents(UriComponents.Scheme | UriComponents.Host | UriComponents.StrongPort, UriFormat.UriEscaped));
        }
        else
        {
            LogUnusable();
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "telemetry export on ({Destination})")]
    private partial void LogOn(string destination);

    [LoggerMessage(Level = LogLevel.Information, Message = "telemetry export off")]
    private partial void LogOff();

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "telemetry export on (OTEL_EXPORTER_OTLP_ENDPOINT is not an http or https URL)")]
    private partial void LogUnusable();
}
