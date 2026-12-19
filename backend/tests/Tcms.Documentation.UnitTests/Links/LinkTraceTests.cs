using System.Diagnostics;
using System.Diagnostics.Metrics;
using NSubstitute;
using Tcms.Documentation.Links;
using Tcms.Tenancy;

namespace Tcms.Documentation.UnitTests.Links;

/// <summary>The <c>documentation.link.write</c> span and <c>tcms.documentation.links.written</c> (plan 029 §4).</summary>
[TestFixture]
public sealed class LinkTraceTests
{
    private readonly List<Activity> spans = [];
    private readonly List<(long Value, string? Kind, string? Operation)> counts = [];
    private ActivityListener spanListener = null!;
    private MeterListener meterListener = null!;

    [SetUp]
    public void Listen()
    {
        spans.Clear();
        counts.Clear();
        spanListener = new ActivityListener
        {
            // By name: the listener is asked while the telemetry class is still initialising.
            ShouldListenTo = source => source.Name == "Tcms.Documentation",
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(spanListener);
        meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Name == "tcms.documentation.links.written")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meterListener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            var read = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value as string);
            counts.Add((value, read["kind"], read["op"]));
        });
        meterListener.Start();
    }

    [TearDown]
    public void StopListening()
    {
        spanListener.Dispose();
        meterListener.Dispose();
    }

    [Test]
    public async Task Should_CountTheLink_When_TheWriteWroteARow()
    {
        await Trace().RunAsync("issue", "delete", Guid.Empty, Guid.Empty, () => Task.FromResult<LinkOutcome>(new LinkWrite<int>.Deleted()));

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new[] { (1L, (string?)"issue", (string?)"delete") }));
            Assert.That(spans.Single().OperationName, Is.EqualTo("documentation.link.write"));
            Assert.That(spans.Single().GetTagItem("outcome"), Is.EqualTo("deleted"));
        });
    }

    [Test]
    public async Task Should_CountNothing_When_TheWriteChangedNothing()
    {
        await Trace().RunAsync("block", "create", Guid.Empty, Guid.Empty, () => Task.FromResult<LinkOutcome>(new LinkWrite<int>.Existing(1)));

        Assert.That((counts, spans.Single().GetTagItem("outcome")), Is.EqualTo((Array.Empty<(long, string?, string?)>(), "existing")));
    }

    [Test]
    public void Should_MarkTheSpanFailed_When_TheWriteThrows()
    {
        Assert.That(
            () => Trace().RunAsync<LinkOutcome>("external", "create", Guid.Empty, Guid.Empty, () => throw new TimeoutException()),
            Throws.TypeOf<TimeoutException>());

        Assert.That((spans.Single().Status, counts), Is.EqualTo((ActivityStatusCode.Error, Array.Empty<(long, string?, string?)>())));
    }

    private static LinkTrace Trace() => new(Substitute.For<ICompanyContext>());
}
