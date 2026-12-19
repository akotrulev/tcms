using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Tcms.Http.Telemetry;

namespace Tcms.Http.UnitTests.Telemetry;

/// <summary>
/// <c>AddTcmsTelemetry()</c> as the host wires it, with an in-memory exporter added to each pipeline in place of the
/// OTLP one: what a test sees here is what the Collector would get.
/// </summary>
[TestFixture]
public sealed class TelemetryServiceCollectionExtensionsTests
{
    private static readonly ModuleTelemetry Probe = TcmsTelemetry.For("Probe");

    private readonly List<Activity> spans = [];
    private readonly List<MetricSnapshot> metrics = [];
    private readonly List<LogRecord> logs = [];

    [SetUp]
    public void Clear()
    {
        spans.Clear();
        metrics.Clear();
        logs.Clear();
    }

    [Test]
    public void Should_ExportATcmsSpanUnderTheBackendResource_When_AModuleStartsOne()
    {
        using var provider = Build();
        var tracing = provider.GetRequiredService<TracerProvider>();

        using (var activity = Probe.Source.StartActivity("probe.work"))
        {
            activity?.SetTag(TelemetryAttributes.CompanyId, Guid.Empty);
        }

        var attributes = tracing.GetResource().Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);
        Assert.Multiple(() =>
        {
            Assert.That(spans.Select(span => span.DisplayName), Is.EqualTo(new[] { "probe.work" }));
            Assert.That(spans.Single().Source.Name, Is.EqualTo("Tcms.Probe"));
            Assert.That(attributes["service.name"], Is.EqualTo("tcms-backend"));
            Assert.That(attributes["service.version"], Is.EqualTo(TelemetryServiceCollectionExtensions.ServiceVersion).And.Not.Empty);
            Assert.That(attributes["deployment.environment"], Is.EqualTo("local"), "Tcms:Environment unset");
        });
    }

    [Test]
    public void Should_NameTheEnvironment_When_TcmsEnvironmentIsSet()
    {
        using var provider = Build(new Dictionary<string, string?> { [TelemetryServiceCollectionExtensions.EnvironmentKey] = "uat" });

        var attributes = provider.GetRequiredService<TracerProvider>().GetResource().Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);

        Assert.That(attributes["deployment.environment"], Is.EqualTo("uat"));
    }

    [Test]
    public void Should_ExportATcmsMetric_When_AModuleCountsSomething()
    {
        using var provider = Build();
        var meters = provider.GetRequiredService<MeterProvider>();
        var counter = Probe.Meter.CreateCounter<long>("tcms.probe.counted", "{thing}");

        counter.Add(2, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, "success"));
        meters.ForceFlush();

        var counted = metrics.Where(metric => metric.Name == "tcms.probe.counted").ToList();
        Assert.That(counted, Is.Not.Empty);
        long total = 0;
        foreach (var point in counted[^1].MetricPoints)
        {
            total += point.GetSumLong();
        }

        Assert.That(total, Is.EqualTo(2));
    }

    [Test]
    public void Should_CarryTheTraceAndSpanIds_When_ALogIsWrittenInsideASpan()
    {
        using var provider = Build();
        _ = provider.GetRequiredService<TracerProvider>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Tcms.Probe");
        ActivityTraceId traceId;
        ActivitySpanId spanId;

        using (var activity = Probe.Source.StartActivity("probe.logged") ?? throw new InvalidOperationException("No listener on Tcms.Probe."))
        {
            traceId = activity.TraceId;
            spanId = activity.SpanId;
#pragma warning disable CA1848, CA2254 // One fixed line, not a production log site.
            logger.LogInformation("inside the span");
#pragma warning restore CA1848, CA2254
        }

        provider.GetRequiredService<LoggerProvider>().ForceFlush();
        var record = logs.Single(log => log.CategoryName == "Tcms.Probe");
        Assert.Multiple(() =>
        {
            Assert.That(record.TraceId, Is.EqualTo(traceId));
            Assert.That(record.SpanId, Is.EqualTo(spanId));
            Assert.That(record.FormattedMessage, Is.EqualTo("inside the span"));
        });
    }

    [TestCase(null, false, TestName = "Should_RegisterNoExporter_When_TheEndpointIsUnset")]
    [TestCase("", false, TestName = "Should_RegisterNoExporter_When_TheEndpointIsEmpty")]
    [TestCase("  ", false, TestName = "Should_RegisterNoExporter_When_TheEndpointIsWhitespace")]
    [TestCase("http://127.0.0.1:4317", true, TestName = "Should_RegisterTheOtlpExporter_When_TheEndpointIsSet")]
    public void Should_RegisterTheExporterOnlyForAnEndpoint(string? endpoint, bool exports)
    {
        var services = new ServiceCollection();

        services.AddTcmsTelemetry(Configuration(Endpoint(endpoint)));

        var exporterAssembly = typeof(OtlpExporterOptions).Assembly;
        Assert.That(services.Any(service => service.ServiceType.Assembly == exporterAssembly), Is.EqualTo(exports));
    }

    [TestCase(null, "telemetry export off")]
    [TestCase("", "telemetry export off")]
    [TestCase("  ", "telemetry export off")]
    [TestCase("http://127.0.0.1:1", "telemetry export on (http://127.0.0.1:1)")]
    [TestCase("https://user:pa55@collector.example/otlp?key=pa55", "telemetry export on (https://collector.example:443)")]
    [TestCase("http://[::1]:4317", "telemetry export on (http://[::1]:4317)")]
    [TestCase("collector:4317", "telemetry export on (OTEL_EXPORTER_OTLP_ENDPOINT is not an http or https URL)")]
    [TestCase("pa55 nonsense", "telemetry export on (OTEL_EXPORTER_OTLP_ENDPOINT is not an http or https URL)")]
    public async Task Should_SayOnceWhereTelemetryGoes_When_TheHostStarts(string? endpoint, string line)
    {
        var written = await StartHostAsync(Endpoint(endpoint));

        Assert.That(
            written.Where(entry => entry.Category == typeof(TelemetryExportAnnouncement).FullName).Select(entry => entry.Message),
            Is.EqualTo(new[] { line }));
        Assert.That(written.Select(entry => entry.Message), Has.None.Contains("pa55"));
    }

    [Test]
    public async Task Should_NeverLogTheHeaders_When_TheCollectorNeedsACredential()
    {
        var settings = Endpoint("http://127.0.0.1:1");
        settings["OTEL_EXPORTER_OTLP_HEADERS"] = "authorization=Basic c2VjcmV0";

        var written = await StartHostAsync(settings);

        Assert.That(written.Select(entry => entry.Message), Has.None.Contains("c2VjcmV0").And.None.Contains("authorization"));
        Assert.That(written.Select(entry => entry.Message), Has.Some.EqualTo("telemetry export on (http://127.0.0.1:1)"));
    }

    [Test]
    public void Should_Start_When_ComposePassesTheOtherExporterSettingsEmpty()
    {
        var settings = Endpoint("http://127.0.0.1:1");
        settings["OTEL_EXPORTER_OTLP_PROTOCOL"] = string.Empty;
        settings["OTEL_EXPORTER_OTLP_HEADERS"] = string.Empty;

        Assert.That(() => StartHostAsync(settings), Throws.Nothing);
    }

    [Test]
    public void Should_FallBackToLocal_When_TcmsEnvironmentIsBlank()
    {
        using var provider = Build(new Dictionary<string, string?> { [TelemetryServiceCollectionExtensions.EnvironmentKey] = " " });

        var attributes = provider.GetRequiredService<TracerProvider>().GetResource().Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);

        Assert.That(attributes["deployment.environment"], Is.EqualTo("local"));
    }

    [TestCase("/actuator/health", false)]
    [TestCase("/actuator/health/db", false)]
    [TestCase("/api/v1/projects", true)]
    [TestCase("/actuator/healthy", true)]
    public void Should_TraceEveryRequestButTheHealthProbe_When_ARequestArrives(string path, bool traced)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;

        Assert.That(TelemetryServiceCollectionExtensions.IsTraced(context), Is.EqualTo(traced));
    }

    private ServiceProvider Build(IReadOnlyDictionary<string, string?>? settings = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTcmsTelemetry(Configuration(settings));
        services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(spans));
        services.ConfigureOpenTelemetryMeterProvider(meters => meters.AddInMemoryExporter(metrics));
        services.ConfigureOpenTelemetryLoggerProvider(logging => logging.AddInMemoryExporter(logs));
        return services.BuildServiceProvider();
    }

    [Test]
    public void Should_UseTheAssemblyVersion_When_TheBuildStampedNoInformationalVersion()
    {
        var unstamped = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("Unstamped") { Version = new Version(2, 3, 4, 5) }, AssemblyBuilderAccess.RunAndCollect);

        Assert.That(TelemetryServiceCollectionExtensions.VersionOf(unstamped), Is.EqualTo("2.3.4.5"));
    }

    private static Dictionary<string, string?> Endpoint(string? endpoint) =>
        endpoint is null ? [] : new() { [TelemetryServiceCollectionExtensions.OtlpEndpointKey] = endpoint };

    /// <summary>A real host, started and stopped, so that its providers are built and its hosted services run.</summary>
    private static async Task<IReadOnlyList<(string Category, string Message)>> StartHostAsync(
        IReadOnlyDictionary<string, string?> settings)
    {
        using var written = new InMemoryLoggerProvider();
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Logging.AddProvider(written);
        builder.Services.AddTcmsTelemetry(builder.Configuration);
        using var host = builder.Build();
        await host.StartAsync();
        await host.StopAsync();
        return [.. written.Entries];
    }

    private static IConfiguration Configuration(IReadOnlyDictionary<string, string?>? settings = null) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build();
}

/// <summary>Keeps every line the host writes, whatever its category.</summary>
internal sealed class InMemoryLoggerProvider : ILoggerProvider
{
    public ConcurrentQueue<(string Category, string Message)> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, Entries);

    public void Dispose()
    {
    }

    private sealed class Logger(string category, ConcurrentQueue<(string Category, string Message)> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            entries.Enqueue((category, formatter(state, exception)));
    }
}
