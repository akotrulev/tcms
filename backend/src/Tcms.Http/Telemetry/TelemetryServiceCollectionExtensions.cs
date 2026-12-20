using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Tcms.Http.Telemetry;

public static class TelemetryServiceCollectionExtensions
{
    /// <summary>The resource's <c>service.name</c> (plan 026 §4).</summary>
    public const string ServiceName = "tcms-backend";

    /// <summary>The configuration key of the resource's <c>deployment.environment</c>.</summary>
    public const string EnvironmentKey = "Tcms:Environment";

    /// <summary><c>deployment.environment</c> when <see cref="EnvironmentKey"/> is unset.</summary>
    public const string DefaultEnvironment = "local";

    /// <summary>The OpenTelemetry-standard variable that switches export on, and says where to (the Collector).</summary>
    public const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>The health probe's path: polled every few seconds, so its server spans would be most of the traces.</summary>
    private static readonly PathString HealthPath = new("/actuator/health");

    /// <summary>
    /// OpenTelemetry traces, metrics and logs for the host: every <c>Tcms.*</c> source and meter
    /// (<see cref="TcmsTelemetry"/>), ASP.NET Core, <c>HttpClient</c> and the .NET runtime, under the resource
    /// <c>tcms-backend</c> / the informational version / <c>Tcms:Environment</c>. A module adds its own library
    /// instrumentation beside it (<c>AddTcmsTenancy()</c> adds Npgsql's).
    /// </summary>
    /// <remarks>
    /// <para>Exports over OTLP (gRPC by default, to the Collector, never a backend) <strong>only when
    /// <see cref="OtlpEndpointKey"/> is set</strong>; empty or whitespace is unset, which is what Compose's
    /// <c>${VAR:-}</c> passes. A started host says which it is (<see cref="TelemetryExportAnnouncement"/>). Unset, the providers still build and every instrument still
    /// records — a test adds an in-memory exporter to the same pipeline — but nothing leaves the process. The
    /// endpoint, protocol and headers are the SDK's own <c>OTEL_EXPORTER_OTLP_*</c> settings, read from
    /// <paramref name="configuration"/>.</para>
    /// <para>Logs go to the OpenTelemetry provider beside the console logger, which stays; each record carries the
    /// current trace and span id.</para>
    /// </remarks>
    public static IServiceCollection AddTcmsTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var telemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => Describe(resource, configuration))
            .WithTracing(tracing => tracing
                .AddSource(TcmsTelemetry.Wildcard)
                .AddAspNetCoreInstrumentation(options => options.Filter = IsTraced)
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter(TcmsTelemetry.Wildcard)
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation())
            .WithLogging(configureBuilder: null, configureOptions: options => options.IncludeFormattedMessage = true);
        if (IsExportConfigured(configuration))
        {
            telemetry.UseOtlpExporter();
        }

        var endpoint = configuration[OtlpEndpointKey];
        services.AddHostedService(provider => new TelemetryExportAnnouncement(
            endpoint, provider.GetRequiredService<ILogger<TelemetryExportAnnouncement>>()));
        return services;
    }

    /// <summary>Whether <see cref="OtlpEndpointKey"/> names somewhere to export to.</summary>
    internal static bool IsExportConfigured(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration[OtlpEndpointKey]);

    /// <summary>Every request but the health probe gets a server span; the probe still counts in the request metrics.</summary>
    internal static bool IsTraced(HttpContext context) => !context.Request.Path.StartsWithSegments(HealthPath);

    /// <summary>The informational version of the build (<c>1.0.0+&lt;commit&gt;</c>): every project ships from one build.</summary>
    internal static string ServiceVersion { get; } = VersionOf(typeof(TcmsTelemetry).Assembly);

    /// <summary><paramref name="assembly"/>'s informational version, else its assembly version.</summary>
    internal static string VersionOf(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? assembly.GetName().Version?.ToString()
        ?? "unknown";

    private static void Describe(ResourceBuilder resource, IConfiguration configuration)
    {
        var environment = configuration[EnvironmentKey];
        resource
            .AddService(ServiceName, serviceVersion: ServiceVersion)
            .AddAttributes(
            [
                new("deployment.environment", string.IsNullOrWhiteSpace(environment) ? DefaultEnvironment : environment),
            ]);
    }
}
