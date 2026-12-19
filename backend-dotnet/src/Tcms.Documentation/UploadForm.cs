using Microsoft.AspNetCore.Http;
using Tcms.Storage;

namespace Tcms.Documentation;

/// <summary>A multipart upload, read by hand so that an over-limit body answers the Java's 413 and not the framework's.</summary>
internal static class UploadForm
{
    private const string Generic = "application/octet-stream";

    /// <summary>The <c>file</c> part's name; also the field every refusal of a file is reported on.</summary>
    public const string FileField = "file";

    /// <summary>
    /// The form, or an empty one when the request is not a form. Null when the body is over the endpoint's limit, which the form reader
    /// reports as <see cref="InvalidDataException"/>.
    /// </summary>
    public static async Task<IFormCollection?> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return FormCollection.Empty;
        }

        try
        {
            return await request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>
    /// The <c>file</c> part with bytes in it, or null. The bytes are held in memory, bounded by the limit, so the checksum and the row
    /// exist before anything touches the disk.
    /// </summary>
    public static async Task<BlobUpload?> FileOfAsync(IFormCollection form, CancellationToken cancellationToken)
    {
        if (form.Files.GetFile(FileField) is not { Length: > 0 } file)
        {
            return null;
        }

        await using var content = file.OpenReadStream();
        using var buffer = new MemoryStream(checked((int)file.Length));
        await content.CopyToAsync(buffer, cancellationToken);
        return new BlobUpload(
            BlobUpload.SanitizeFilename(file.FileName),
            string.IsNullOrWhiteSpace(file.ContentType) ? Generic : file.ContentType,
            file.Length,
            buffer.ToArray());
    }
}
