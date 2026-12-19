using Microsoft.Net.Http.Headers;

namespace Tcms.Storage;

/// <summary>A download's two headers made of client strings: the filename and the content type stored at upload.</summary>
public static class DownloadHeaders
{
    private const string Generic = "application/octet-stream";

    /// <summary>
    /// Kestrel refuses a header outside ASCII with a 500, and a macOS screenshot's name holds U+202F: such a name travels as RFC 6266's
    /// <c>filename*</c> beside an ASCII <c>filename</c>.
    /// </summary>
    public static string Disposition(string disposition, string filename)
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
    public static string ServedType(string stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return IsHeaderText(stored) && MediaTypeHeaderValue.TryParse(stored, out var parsed) ? parsed.ToString() : Generic;
    }

    private static bool IsHeaderText(string value) => !value.AsSpan().ContainsAnyExceptInRange(' ', '~');
}
