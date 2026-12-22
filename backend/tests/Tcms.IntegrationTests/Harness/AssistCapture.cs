using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A measurement of a <c>tcms.assist.*</c> counter.</summary>
public sealed record AssistMeasurement(string Instrument, long Value, IReadOnlyDictionary<string, string> Tags);

/// <summary>
/// Every log line, span and <c>tcms.assist.*</c> measurement of a host, kept in memory for a sweep (plan 039 Q1). The span and
/// meter listeners are process-wide, so a test reads the spans of its own trace id only.
/// </summary>
public sealed class AssistCapture : ILoggerProvider
{
    private readonly ConcurrentQueue<string> lines = new();
    private readonly ConcurrentQueue<Activity> spans = new();
    private readonly ConcurrentQueue<AssistMeasurement> measurements = new();
    private readonly ActivityListener activities;
    private readonly MeterListener meters = new();

    public AssistCapture()
    {
        activities = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Enqueue,
        };
        ActivitySource.AddActivityListener(activities);
        meters.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Name.StartsWith("tcms.assist.", StringComparison.Ordinal))
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        meters.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument.Name, value, tags));
        meters.SetMeasurementEventCallback<int>((instrument, value, tags, _) => Record(instrument.Name, value, tags));
        meters.Start();
    }

    public IReadOnlyList<string> Lines => lines.ToList();

    public IReadOnlyList<AssistMeasurement> Measurements => measurements.ToList();

    public IReadOnlyList<Activity> SpansOf(string traceId) =>
        spans.Where(span => span.TraceId.ToHexString() == traceId).ToList();

    /// <summary>Every span's name, tags and events as one text each.</summary>
    public IReadOnlyList<string> SpanTextsOf(string traceId) =>
        SpansOf(traceId)
            .Select(span => span.DisplayName
                + " " + string.Join(" ", span.TagObjects.Select(tag => $"{tag.Key}={tag.Value}"))
                + " " + string.Join(" ", span.Events.SelectMany(e => e.Tags).Select(tag => $"{tag.Key}={tag.Value}")))
            .ToList();

    public ILogger CreateLogger(string categoryName) => new Logger(lines);

    public void Dispose()
    {
        activities.Dispose();
        meters.Dispose();
    }

    private void Record(string instrument, long value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var tag in tags)
        {
            copy[tag.Key] = tag.Value?.ToString() ?? string.Empty;
        }

        measurements.Enqueue(new AssistMeasurement(instrument, value, copy));
    }

    private sealed class Logger(ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            lines.Enqueue(state.ToString() ?? string.Empty);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? string.Join(" ", pairs.Select(pair => $"{pair.Key}={pair.Value}"))
                : string.Empty;
            lines.Enqueue($"{formatter(state, exception)} {values} {exception}");
        }
    }
}
