using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using Tcms.Http;
using Tcms.Storage;

namespace Tcms.Repository.Attachments;

/// <summary>
/// Files on a case. No collection <c>GET</c>, deliberately: the list is <c>TestCase.attachments</c> on the detail, which is the only screen that
/// shows it, and a second read path would be a second answer to "what is attached to this case".
/// </summary>
public static class CaseAttachmentEndpoints
{
    private const string Route = "/projects/{projectId:guid}/cases/{caseId:guid}/attachments";
    private const string FileField = "file";
    private const string Generic = "application/octet-stream";

    public static RouteGroupBuilder MapCaseAttachmentEndpoints(this RouteGroupBuilder api, StorageOptions limits)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Route, AttachAsync).WithUploadLimits(limits);
        api.MapGet(Route + "/{attachmentId:guid}/content", ContentAsync);
        api.MapDelete(Route + "/{attachmentId:guid}", DeleteAsync);
        return api;
    }

    /// <summary>
    /// The form is read here, not bound, so a part over the file limit answers the Java's 413 body: the framework reports it as an exception the
    /// shared handler cannot word for somebody whose only fix is a smaller file. Bytes are held in memory, bounded by the limit, so the checksum
    /// and the row exist before anything touches the disk.
    /// </summary>
    internal static async Task<IResult> AttachAsync(
        Guid projectId, Guid caseId, HttpContext http, CaseAttachmentService files, CancellationToken cancellationToken)
    {
        if (!http.Request.HasFormContentType)
        {
            return NoFile();
        }

        IFormCollection form;
        try
        {
            form = await http.Request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return ProblemResults.PayloadTooLarge("File too large", "Attachments are limited to 10 MB. Attach a smaller file.");
        }

        if (form.Files.GetFile(FileField) is not { Length: > 0 } file)
        {
            return NoFile();
        }

        await using var content = file.OpenReadStream();
        using var buffer = new MemoryStream(checked((int)file.Length));
        await content.CopyToAsync(buffer, cancellationToken);
        var upload = new BlobUpload(
            BlobUpload.SanitizeFilename(file.FileName),
            string.IsNullOrWhiteSpace(file.ContentType) ? Generic : file.ContentType,
            file.Length,
            buffer.ToArray());

        return await files.AttachAsync(http.User.UserId(), projectId, caseId, upload, cancellationToken) switch
        {
            AttachmentWrite.Attached attached => Results.Created(attached.File.Url, attached.File),
            var refused => Refusal(refused),
        };
    }

    /// <summary>
    /// <c>inline</c>, so a reference screenshot renders beside the steps it belongs to. The filename is the one client string that reaches a
    /// response header, so it is neutralised; a stored content type that cannot be parsed is served as generic bytes rather than turning every
    /// download of that file into a 500.
    /// </summary>
    internal static async Task<IResult> ContentAsync(
        Guid projectId, Guid caseId, Guid attachmentId, HttpContext http, CaseAttachmentService files, CancellationToken cancellationToken)
    {
        if (await files.OpenAsync(http.User.UserId(), projectId, caseId, attachmentId, cancellationToken) is not { } download)
        {
            return Results.NotFound();
        }

        http.Response.ContentLength = download.Blob.Size;
        http.Response.Headers.ContentDisposition = $"inline; filename=\"{BlobUpload.HeaderSafeFilename(download.Filename)}\"";
        return Results.Stream(download.Blob.Content, MediaTypeHeaderValue.TryParse(download.ContentType, out var parsed) ? parsed.ToString() : Generic);
    }

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid caseId, Guid attachmentId, HttpContext http, CaseAttachmentService files, CancellationToken cancellationToken) =>
        await files.DeleteAsync(http.User.UserId(), projectId, caseId, attachmentId, cancellationToken) switch
        {
            AttachmentWrite.Deleted => Results.NoContent(),
            var refused => Refusal(refused),
        };

    internal static IResult Refusal(AttachmentWrite outcome) => outcome switch
    {
        AttachmentWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to edit cases in this project."),
        AttachmentWrite.Invalid invalid => Invalid(invalid.Field, invalid.Message),
        AttachmentWrite.NotFound => Results.NotFound(),
        _ => throw new InvalidOperationException($"A {outcome.Name} attachment write was mapped as a problem."),
    };

    private static ProblemResult NoFile() => Invalid(FileField, "Choose a file to attach.");

    private static ProblemResult Invalid(string field, string message) =>
        ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });
}
