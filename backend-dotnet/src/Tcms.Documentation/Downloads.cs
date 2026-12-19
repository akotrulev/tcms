using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Tcms.Storage;

namespace Tcms.Documentation;

/// <summary>A download's response. The filename and the content type are client strings on their way into headers.</summary>
internal static class Downloads
{
    /// <summary>Rendered beside the text that shows it: a page's files.</summary>
    public const string Inline = "inline";

    /// <summary>Saved, not rendered: a registered document.</summary>
    public const string Attachment = "attachment";

    private const string Generic = "application/octet-stream";

    public static IResult Serve(HttpContext http, FileDownload download, string disposition)
    {
        http.Response.ContentLength = download.Blob.Size;
        http.Response.Headers.ContentDisposition = Disposition(disposition, download.Filename);
        return Results.Stream(download.Blob.Content, ServedType(download.ContentType));
    }

    /// <summary>
    /// Kestrel refuses a header outside ASCII with a 500, and a macOS screenshot's name holds U+202F: such a name travels as RFC 6266's
    /// <c>filename*</c> beside an ASCII <c>filename</c>. Restated from <c>execution</c>'s, which this module may not see.
    /// </summary>
    internal static string Disposition(string disposition, string filename)
    {
        var safe = BlobUpload.HeaderSafeFilename(filename);
        if (IsHeaderText(safe))
        {
            return $"{disposition}; filename=\"{safe}\"";
        }

        var header = new ContentDispositionHeaderValue(disposition);
        header.SetHttpFileName(safe);
        return header.ToString();
    }

    /// <summary>A stored content type that cannot be a header is served as generic bytes.</summary>
    internal static string ServedType(string stored) =>
        IsHeaderText(stored) && MediaTypeHeaderValue.TryParse(stored, out var parsed) ? parsed.ToString() : Generic;

    private static bool IsHeaderText(string value) => !value.AsSpan().ContainsAnyExceptInRange(' ', '~');
}
