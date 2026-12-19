using Tcms.Http.Telemetry;

namespace Tcms.Reporting;

/// <summary>
/// Which formats this server can produce — the Java <c>ReportRenderers</c>. It is read off the registered renderers, so
/// adding one is what makes its format requestable, and two claiming one format are refused: it would be a silent choice
/// of which bytes a client downloads.
/// </summary>
internal sealed class ReportRenderers
{
    private readonly Dictionary<ReportFormat, IReportRenderer> byFormat = [];

    public ReportRenderers(IEnumerable<IReportRenderer> renderers)
    {
        foreach (var renderer in renderers)
        {
            if (!byFormat.TryAdd(renderer.Format, renderer))
            {
                throw new InvalidOperationException(
                    $"Two renderers claim {renderer.Format}: "
                    + $"{byFormat[renderer.Format].GetType().FullName} and {renderer.GetType().FullName}");
            }
        }
    }

    /// <summary>Every format with a renderer, in the enum's order.</summary>
    public IReadOnlyList<ReportFormat> Supported => [.. byFormat.Keys.Order()];

    public bool Supports(ReportFormat format) => byFormat.ContainsKey(format);

    /// <summary>Null for a format this server no longer renders, whose stored artifacts are still downloadable.</summary>
    public IReportRenderer? Find(ReportFormat format) => byFormat.GetValueOrDefault(format);

    /// <summary>The renderer of an accepted job; a format nothing renders here is a defect in the request's validation.</summary>
    public IReportRenderer Require(ReportFormat format) =>
        Find(format) ?? throw new InvalidOperationException($"No renderer for {format}, yet a job was accepted for it");

    /// <summary>The bytes of <paramref name="document"/>, under the render span.</summary>
    public byte[] Render(ReportFormat format, ReportDocument document)
    {
        var renderer = Require(format);
        using var span = ReportingTelemetry.Source.StartActivity(ReportingTelemetry.RenderSpan);
        span?.SetTag(ReportingTelemetry.FormatTag, renderer.FileExtension);
        try
        {
            return renderer.Render(document);
        }
        catch (Exception failure)
        {
            span.Failed(failure);
            throw;
        }
    }
}
