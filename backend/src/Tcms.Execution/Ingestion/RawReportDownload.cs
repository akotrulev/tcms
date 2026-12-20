using Tcms.Http.Contract;
using Tcms.Storage;

namespace Tcms.Execution.Ingestion;

/// <summary>A stored upload, ready to serve. The response disposes the blob's stream.</summary>
internal sealed record RawReportDownload(string Filename, string ContentType, StoredBlob Blob)
{
    /// <summary>
    /// The end of the file name and the media type. Two dialects are XML and no media type tells them apart, so the name does.
    /// </summary>
    public static (string Suffix, string ContentType) DialectOf(ReportFormat format) => format switch
    {
        ReportFormat.JUNIT => ("-junit.xml", "application/xml"),
        ReportFormat.TESTNG => ("-testng.xml", "application/xml"),
        ReportFormat.ALLURE => ("-allure.json", "application/json"),
        ReportFormat.CUCUMBER => ("-cucumber.json", "application/json"),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Not a report format."),
    };
}
