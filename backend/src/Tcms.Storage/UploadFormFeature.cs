using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace Tcms.Storage;

/// <summary>
/// An upload's multipart form, read part by part for one reason: a quote inside a filename. The framework's reader refuses an unescaped one,
/// which an upload endpoint answered as "File too large", and keeps the backslash of an escaped one, which then reads as a path. The Java kept
/// the quote both ways (plan 033 W1-07). A file part over <see cref="UploadLimits.MemoryThresholdBytes"/> is buffered in a temporary file that
/// goes when the response does; a field over it is refused, because a field is read into one string.
/// </summary>
internal sealed class UploadFormFeature(HttpRequest request, long partLimit) : IFormFeature
{
    private const int MaxParts = 1024;
    private const int MaxBoundaryLength = 128;
    private const string FormData = "form-data";
    private const string QuotedFileName = "filename=\"";

    public bool HasFormContentType => true;

    public IFormCollection? Form { get; set; }

    public static bool Reads(HttpRequest request) =>
        MediaTypeHeaderValue.TryParse(request.ContentType, out var type) && type.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase);

    public IFormCollection ReadForm() => throw new NotSupportedException("An upload is read asynchronously.");

    /// <exception cref="InvalidDataException">A part, or the number of parts, is over its limit.</exception>
    /// <exception cref="BadHttpRequestException">The body is not a form that can be read.</exception>
    public async Task<IFormCollection> ReadFormAsync(CancellationToken cancellationToken) => Form ??= await ReadPartsAsync(cancellationToken);

    private async Task<IFormCollection> ReadPartsAsync(CancellationToken cancellationToken)
    {
        var reader = new MultipartReader(Boundary(), request.Body) { BodyLengthLimit = partLimit };
        var fields = new KeyValueAccumulator();
        var files = new FormFileCollection();
        var parts = 0;
        while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
        {
            if (++parts > MaxParts)
            {
                throw new InvalidDataException($"A form holds at most {MaxParts} parts.");
            }

            if (!TryName(section.ContentDisposition, out var name, out var filename))
            {
                throw Malformed("A form part has no readable Content-Disposition.");
            }

            if (filename is null)
            {
                fields.Append(name, await ReadFieldAsync(section, cancellationToken));
                continue;
            }

            var content = await BufferFileAsync(section, cancellationToken);
            files.Add(new FormFile(content, 0, content.Length, name, filename) { Headers = new HeaderDictionary(section.Headers) });
        }

        return new FormCollection(fields.GetResults(), files);
    }

    private async Task<Stream> BufferFileAsync(MultipartSection section, CancellationToken cancellationToken)
    {
        var content = new FileBufferingReadStream(section.Body, UploadLimits.MemoryThresholdBytes);
        request.HttpContext.Response.RegisterForDispose(content);
        await content.DrainAsync(cancellationToken);
        return content;
    }

    private static async Task<string> ReadFieldAsync(MultipartSection section, CancellationToken cancellationToken)
    {
        var value = new MemoryStream();
        var chunk = new byte[4096];
        int read;
        while ((read = await section.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (value.Length + read > UploadLimits.MemoryThresholdBytes)
            {
                throw new InvalidDataException($"A form field holds at most {UploadLimits.MemoryThresholdBytes} bytes.");
            }

            await value.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        value.Position = 0;
        section.Body = value;
        return await section.ReadAsStringAsync(cancellationToken);
    }

    private string Boundary()
    {
        var boundary = HeaderUtilities.RemoveQuotes(MediaTypeHeaderValue.Parse(request.ContentType).Boundary).Value;
        return boundary is { Length: > 0 and <= MaxBoundaryLength } ? boundary : throw Malformed("A form needs a boundary.");
    }

    /// <summary>The part's field name, and its filename when it is a file. <c>filename*</c> wins over <c>filename</c>.</summary>
    internal static bool TryName(string? disposition, [NotNullWhen(true)] out string? name, out string? filename)
    {
        var header = disposition ?? string.Empty;
        var quoted = CutFileName(ref header);
        if (!ContentDispositionHeaderValue.TryParse(header, out var parsed) || !parsed.DispositionType.Equals(FormData, StringComparison.OrdinalIgnoreCase))
        {
            name = null;
            filename = null;
            return false;
        }

        name = HeaderUtilities.RemoveQuotes(parsed.Name).Value ?? string.Empty;
        filename = parsed.FileNameStar.Value ?? quoted ?? (parsed.FileName.HasValue ? HeaderUtilities.RemoveQuotes(parsed.FileName).Value : null);
        return true;
    }

    /// <summary>
    /// The quoted <c>filename</c>, which ends at the last quote of its parameter rather than the first one inside it, or null when the header has
    /// none. The header is left holding a placeholder there, so the framework's parser can read everything else.
    /// </summary>
    private static string? CutFileName(ref string header)
    {
        var found = header.IndexOf(QuotedFileName, StringComparison.OrdinalIgnoreCase);
        if (found <= 0 || header[found - 1] is not (' ' or ';'))
        {
            return null;
        }

        var start = found + QuotedFileName.Length;
        for (var end = header.IndexOf('"', start); end >= 0; end = header.IndexOf('"', end + 1))
        {
            var rest = header.AsSpan(end + 1).TrimStart();
            if (header[end - 1] != '\\' && (rest.IsEmpty || rest[0] == ';'))
            {
                var value = header[start..end].Replace("\\\"", "\"", StringComparison.Ordinal);
                header = string.Concat(header.AsSpan(0, start), "x", header.AsSpan(end));
                return value;
            }
        }

        return null;
    }

    private static BadHttpRequestException Malformed(string reason) => new(reason);
}
