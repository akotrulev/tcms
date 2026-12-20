using System.Diagnostics;
using System.Diagnostics.Metrics;
using NSubstitute;
using Tcms.Documentation.Artifacts;
using Tcms.Tenancy;

namespace Tcms.Documentation.UnitTests;

/// <summary>The artifact and upload signals of plan 029 §4.</summary>
[TestFixture]
public sealed class WriteSignalsTests
{
    private readonly List<Activity> spans = [];
    private readonly List<(string Instrument, long Value, string Tags)> measurements = [];
    private ActivityListener spanListener = null!;
    private MeterListener meterListener = null!;

    [SetUp]
    public void Listen()
    {
        spans.Clear();
        measurements.Clear();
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
                if (instrument.Name.StartsWith("tcms.documentation.file.", StringComparison.Ordinal))
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => measurements.Add(
            (instrument.Name, value, string.Join(",", tags.ToArray().Select(tag => $"{tag.Key}={tag.Value}")))));
        meterListener.Start();
    }

    [TearDown]
    public void StopListening()
    {
        spanListener.Dispose();
        meterListener.Dispose();
    }

    [Test]
    public void Should_CountAndSizeTheFile_When_AnUploadIsStored()
    {
        DocumentationTelemetry.CountStoredFile(DocumentationTelemetry.ArtifactOwner, 9);

        Assert.That(measurements, Is.EqualTo(new[]
        {
            ("tcms.documentation.file.uploaded", 1L, "owner=artifact,outcome=stored"),
            ("tcms.documentation.file.size", 9L, "owner=artifact"),
        }));
    }

    [Test]
    public void Should_CountOnly_When_AnUploadIsRefused()
    {
        DocumentationTelemetry.CountRefusedFile(DocumentationTelemetry.DocPageOwner);

        Assert.That(measurements, Is.EqualTo(new[] { ("tcms.documentation.file.uploaded", 1L, "owner=doc_page,outcome=refused") }));
    }

    [Test]
    public async Task Should_TagTheOutcome_When_AWriteAnswers()
    {
        await Span().RunAsync(
            DocumentationTelemetry.ArtifactWriteSpan, Guid.Empty, Guid.Empty, new KeyValuePair<string, string>("op", "delete"),
            () => Task.FromResult<ArtifactWrite>(new ArtifactWrite.Deleted()));

        var span = spans.Single();
        Assert.That(
            (span.OperationName, span.GetTagItem("op"), span.GetTagItem("outcome")),
            Is.EqualTo(("documentation.artifact.write", (object?)"delete", (object?)"deleted")));
    }

    [Test]
    public void Should_MarkTheSpanFailed_When_TheWriteThrows()
    {
        Assert.That(
            () => Span().RunAsync(
                DocumentationTelemetry.FileUploadSpan, Guid.Empty, Guid.Empty, new KeyValuePair<string, string>("owner", "artifact"),
                () => Task.FromException<ArtifactWrite>(new IOException("disk"))),
            Throws.InstanceOf<IOException>());

        Assert.That(spans.Single().Status, Is.EqualTo(ActivityStatusCode.Error));
    }

    private static WriteSpan Span() => new(Substitute.For<ICompanyContext>());
}
