using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Tcms.Http.Telemetry;

namespace Tcms.Tenancy.UnitTests;

/// <summary>
/// An in-memory tracer and meter provider on every <c>Tcms.*</c> source and meter — the subscription
/// <c>AddTcmsTelemetry()</c> makes — for the life of one test.
/// </summary>
internal sealed class TelemetryCapture : IDisposable
{
    private readonly TracerProvider tracing;
    private readonly MeterProvider meters;
    private readonly List<MetricSnapshot> metrics = [];

    public TelemetryCapture()
    {
        tracing = Sdk.CreateTracerProviderBuilder().AddSource(TcmsTelemetry.Wildcard).AddInMemoryExporter(Spans).Build();
        meters = Sdk.CreateMeterProviderBuilder().AddMeter(TcmsTelemetry.Wildcard).AddInMemoryExporter(metrics).Build();
    }

    public List<Activity> Spans { get; } = [];

    /// <summary>Every point of <paramref name="name"/> since the capture began, each with its tags: the newest (cumulative) snapshot.</summary>
    public IReadOnlyList<(long Value, IReadOnlyDictionary<string, object?> Tags)> Points(string name)
    {
        metrics.Clear();
        meters.ForceFlush();
        var points = new List<(long, IReadOnlyDictionary<string, object?>)>();
        foreach (var metric in metrics.Where(metric => metric.Name == name).TakeLast(1))
        {
            foreach (var point in metric.MetricPoints)
            {
                var tags = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var tag in point.Tags)
                {
                    tags[tag.Key] = tag.Value;
                }

                points.Add((point.GetSumLong(), tags));
            }
        }

        return points;
    }

    public void Dispose()
    {
        tracing.Dispose();
        meters.Dispose();
    }
}
