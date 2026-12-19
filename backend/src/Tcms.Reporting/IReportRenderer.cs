namespace Tcms.Reporting;

/// <summary>One format's bytes of a <see cref="ReportDocument"/> — the Java <c>ReportRenderer</c>. One renderer per format.</summary>
internal interface IReportRenderer
{
    ReportFormat Format { get; }

    /// <summary>The media type the download serves these bytes as.</summary>
    string ContentType { get; }

    /// <summary>The extension of a downloaded file, without the dot.</summary>
    string FileExtension { get; }

    /// <summary>The whole artifact, its encoding included. The same document gives the same bytes on every host.</summary>
    byte[] Render(ReportDocument document);
}
