using System.Text.Encodings.Web;
using System.Text.Json;

namespace Tcms.Reporting;

/// <summary>
/// The document as JSON — the Java <c>JsonReportRenderer</c>. Every job stores it beside the format asked for, and the
/// on-screen view reads it, so the screen and the export are one model rendered twice.
/// </summary>
/// <remarks>
/// Its own options, not the API's: a stored artifact outlives the deployment that wrote it, and a change to the wire must
/// not change its shape. Nulls are written, so a reader tells "no table" from a producer that knew of none, and non-ASCII
/// stays as it was typed.
/// </remarks>
internal sealed class JsonReportRenderer : IReportRenderer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public ReportFormat Format => ReportFormat.JSON;

    public string ContentType => "application/json; charset=utf-8";

    public string FileExtension => "json";

    public byte[] Render(ReportDocument document) => JsonSerializer.SerializeToUtf8Bytes(document, Options);
}
