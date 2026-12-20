using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Storage;
using AttachmentView = Tcms.Http.Contract.Attachment;

namespace Tcms.Tracker.Attachments;

/// <summary><c>POST /projects/{projectId}/uploads</c>: a file stored as a draft before anything names it (plan 035 §2).</summary>
public static class UploadEndpoints
{
    private const string Uploads = "/projects/{projectId:guid}/uploads";
    private const string FileField = "file";
    private const string Generic = "application/octet-stream";

    public static RouteGroupBuilder MapUploadEndpoints(this RouteGroupBuilder api, StorageOptions limits)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Uploads, UploadAsync).WithUploadLimits(limits);
        return api;
    }

    /// <summary>The form is read here, not bound, so a part over the file limit answers a 413 the caller can act on.</summary>
    internal static async Task<IResult> UploadAsync(
        Guid projectId, HttpContext http, IssueAttachmentService files, CancellationToken cancellationToken)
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
            return ProblemResults.PayloadTooLarge("File too large", "Attachments are limited to 100 MB. Attach a smaller file.");
        }

        if (form.Files.GetFile(FileField) is not { Length: > 0 } file)
        {
            return NoFile();
        }

        await using var content = file.OpenReadStream();
        var upload = new BlobUpload(
            BlobUpload.SanitizeFilename(file.FileName),
            string.IsNullOrWhiteSpace(file.ContentType) ? Generic : file.ContentType,
            file.Length,
            content);
        return Answer(await files.UploadAsync(http.User.UserId(), projectId, upload, cancellationToken));
    }

    internal static IResult Answer(TrackerGate<AttachmentView> gate) => gate switch
    {
        TrackerGate<AttachmentView>.Allowed stored => Results.Created((string?)null, stored.Value),
        TrackerGate<AttachmentView>.Denied =>
            ProblemResults.Forbidden("You do not have permission to add files to issues in this project."),
        _ => Results.NotFound(),
    };

    private static ProblemResult NoFile() =>
        ProblemResults.BadRequest(FieldErrors.One(FileField, "Choose a file to attach."));
}
