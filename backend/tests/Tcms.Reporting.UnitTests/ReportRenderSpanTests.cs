using System.Diagnostics;

namespace Tcms.Reporting.UnitTests;

/// <summary>Rendering runs under plan 031 §4's span, which names the format.</summary>
[TestFixture]
public sealed class ReportRenderSpanTests
{
    private sealed class BrokenRenderer : IReportRenderer
    {
        public ReportFormat Format => ReportFormat.CSV;

        public string ContentType => "text/csv";

        public string FileExtension => "csv";

        public byte[] Render(ReportDocument document) => throw new FormatException("no");
    }

    private static readonly ReportDocument Document = new(
        new ReportHeader("t", "d", "c", "p", "n", "w", "a", "f", []), new ReportModel("t", [], []));

    private static ActivityListener Listening(List<Activity> stopped)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Reporting",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    [Test]
    public void Should_NameTheFormatOnTheSpan_When_Rendering()
    {
        var stopped = new List<Activity>();
        using var listener = Listening(stopped);

        var bytes = new ReportRenderers([new MarkdownReportRenderer()]).Render(ReportFormat.MD, Document);

        var span = stopped.Single();
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.EqualTo(new MarkdownReportRenderer().Render(Document)));
            Assert.That(span.OperationName, Is.EqualTo("reporting.render"));
            Assert.That(span.GetTagItem("format"), Is.EqualTo("md"));
            Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Unset));
        });
    }

    [Test]
    public void Should_FailTheSpan_When_TheRendererThrows()
    {
        var stopped = new List<Activity>();
        using var listener = Listening(stopped);

        Assert.Throws<FormatException>(() => new ReportRenderers([new BrokenRenderer()]).Render(ReportFormat.CSV, Document));

        Assert.That(stopped.Single().Status, Is.EqualTo(ActivityStatusCode.Error));
    }
}
