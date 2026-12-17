using System.Diagnostics;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// Plan 026 O2: the outbox's signals, through the host's own <c>AddTcmsTelemetry()</c> pipeline with an in-memory
/// exporter beside it — <c>outbox.dispatch</c> per event (<c>event_type</c>, <c>tcms.company.id</c>), the
/// <c>job.company</c> its handlers run in, a log line on the span's trace, and <c>tcms.outbox.delivered</c> /
/// <c>tcms.outbox.failed</c> (<c>outcome</c> = <c>retry</c> | <c>dead</c>) with no id on either.
/// </summary>
/// <remarks>
/// Here and not in <c>Tcms.Tenancy.UnitTests</c>, because the dispatcher reads and locks real rows (plan 026 D9).
/// The sources and meters are process-wide and fixtures run in parallel, so spans are picked by this test's fresh
/// company and counts by this fixture's own event types, as the difference across the test.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class OutboxTelemetryTests : DotnetOnlyTest
{
    private const string Handled = "test.telemetry";
    private const string Unclaimed = "test.telemetry.unclaimed";

    private readonly RecordingOutboxHandler handler = new(Handled);
    private readonly LockedCollection<Activity> spans = new();
    private readonly LockedCollection<MetricSnapshot> metrics = new();
    private readonly LockedCollection<LogRecord> logs = new();
    private readonly Lock reading = new();
    private TcmsAppFactory? host;
    private Guid company;

    private TcmsAppFactory Host => host ?? throw new InvalidOperationException("OneTimeSetUp has not started the host.");

    private OutboxFlow Outbox => new(Host, Ids.NewId());

    [OneTimeSetUp]
    public void StartAHostWithAnInMemoryExporter()
    {
        host = new TcmsAppFactory(
            Postgres.AppConnectionStringPooled,
            builder =>
            {
                foreach (var (key, value) in OutboxBinding.HostSettings)
                {
                    builder.UseSetting(key, value);
                }

                builder.ConfigureTestServices(services =>
                {
                    OutboxBinding.AddHandlers(services, [handler]);
                    services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(spans));
                    services.ConfigureOpenTelemetryMeterProvider(meters => meters.AddInMemoryExporter(metrics));
                    services.ConfigureOpenTelemetryLoggerProvider(logging => logging.AddInMemoryExporter(logs));
                });
            });
        Host.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheHost()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SeedACompany()
    {
        handler.Reset();
        company = await Seed.CompanyAsync(Cancellation);
    }

    [Test]
    public async Task Should_TraceCountAndLogTheDelivery_When_AHandlerTakesTheEvent()
    {
        var before = Count("tcms.outbox.delivered", Handled, outcome: null);
        await Outbox.RecordAsync(company, Handled, "hello", Cancellation);

        await Outbox.DispatchAsync(company, Cancellation);

        var dispatch = DispatchSpan();
        Assert.Multiple(() =>
        {
            Assert.That(dispatch.GetTagItem("event_type"), Is.EqualTo(Handled));
            Assert.That(dispatch.Source.Name, Is.EqualTo("Tcms.Tenancy"));
            Assert.That(dispatch.Status, Is.EqualTo(ActivityStatusCode.Unset));
            Assert.That(
                Snapshot().Where(span => span.ParentSpanId == dispatch.SpanId).Select(span => span.DisplayName),
                Does.Contain("job.company"),
                "the handlers run in a job.company span under the dispatch");
            Assert.That(Count("tcms.outbox.delivered", Handled, outcome: null) - before, Is.EqualTo(1));
            Assert.That(TagKeys("tcms.outbox.delivered"), Is.EquivalentTo(new[] { "event_type" }), "a metric never carries the company id");
            Assert.That(LogsOn(dispatch), Has.Some.Contains("delivered"), "a log line on the trace, which Loki's check looks for");
        });
    }

    [Test]
    public async Task Should_FailTheSpanAndCountARetry_When_TheHandlerFailsBelowTheCeiling()
    {
        handler.FailWith(new InvalidOperationException("the relay is down"));
        var before = Count("tcms.outbox.failed", Handled, "retry");
        await Outbox.RecordAsync(company, Handled, "retry me", Cancellation);

        await Outbox.DispatchAsync(company, Cancellation);

        var dispatch = DispatchSpan();
        Assert.Multiple(() =>
        {
            Assert.That(dispatch.Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(dispatch.StatusDescription, Is.EqualTo(nameof(InvalidOperationException)));
            Assert.That(dispatch.Events.Select(e => e.Name), Does.Contain("exception"));
            Assert.That(Count("tcms.outbox.failed", Handled, "retry") - before, Is.EqualTo(1));
            Assert.That(TagKeys("tcms.outbox.failed"), Is.EquivalentTo(new[] { "event_type", "outcome" }));
        });
    }

    [Test]
    public async Task Should_CountItDead_When_TheAttemptCeilingIsReached()
    {
        handler.FailWith(new InvalidOperationException("still down"));
        var retries = Count("tcms.outbox.failed", Handled, "retry");
        var dead = Count("tcms.outbox.failed", Handled, "dead");
        await Outbox.RecordAsync(company, Handled, "doomed", Cancellation);

        await Outbox.DispatchAsync(company, Cancellation);
        await Outbox.DispatchAsync(company, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(Count("tcms.outbox.failed", Handled, "retry") - retries, Is.EqualTo(1), "attempt 1 of 2");
            Assert.That(Count("tcms.outbox.failed", Handled, "dead") - dead, Is.EqualTo(1), "attempt 2 parks it FAILED: no attempt follows");
        });
    }

    [Test]
    public async Task Should_FailTheSpanAndCountItDead_When_NoHandlerClaimsTheType()
    {
        var before = Count("tcms.outbox.failed", Unclaimed, "dead");
        await Outbox.RecordAsync(company, Unclaimed, "nobody wants this", Cancellation);

        await Outbox.DispatchAsync(company, Cancellation);

        var dispatch = DispatchSpan();
        Assert.Multiple(() =>
        {
            Assert.That(dispatch.GetTagItem("event_type"), Is.EqualTo(Unclaimed));
            Assert.That(dispatch.Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(Count("tcms.outbox.failed", Unclaimed, "dead") - before, Is.EqualTo(1));
        });
    }

    private Activity DispatchSpan() =>
        Snapshot().Single(span => span.DisplayName == "outbox.dispatch" && Equals(span.GetTagItem("tcms.company.id"), company));

    private IReadOnlyList<Activity> Snapshot() => spans.Snapshot();

    private List<string?> LogsOn(Activity span)
    {
        Host.Services.GetRequiredService<LoggerProvider>().ForceFlush();
        return logs.Snapshot().Where(log => log.TraceId == span.TraceId).Select(log => log.FormattedMessage).ToList();
    }

    /// <summary>The cumulative sum of <paramref name="name"/> for one event type (and outcome, when given).</summary>
    private long Count(string name, string eventType, string? outcome) =>
        Points(name)
            .Where(point => Equals(point.Tags.GetValueOrDefault("event_type"), eventType)
                && (outcome is null || Equals(point.Tags.GetValueOrDefault("outcome"), outcome)))
            .Sum(point => point.Value);

    private IEnumerable<string> TagKeys(string name) => Points(name).SelectMany(point => point.Tags.Keys).Distinct();

    private List<(long Value, Dictionary<string, object?> Tags)> Points(string name)
    {
        lock (reading)
        {
            metrics.Clear();
            Host.Services.GetRequiredService<MeterProvider>().ForceFlush();
            var points = new List<(long, Dictionary<string, object?>)>();
            foreach (var metric in metrics.Snapshot().Where(metric => metric.Name == name).TakeLast(1))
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
    }
}
