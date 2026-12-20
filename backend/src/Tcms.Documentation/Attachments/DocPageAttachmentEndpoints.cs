using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Storage;

namespace Tcms.Documentation.Attachments;

/// <summary>
/// Files on a documentation page — the Java <c>DocPageAttachmentController</c>. No collection <c>GET</c>: the list is on the page's
/// own read.
/// </summary>
public static class DocPageAttachmentEndpoints
{
    private const string Files = "/projects/{projectId:guid}/doc-pages/{pageId:guid}/attachments";
    private const string Entry = Files + "/{attachmentId:guid}";

    public static RouteGroupBuilder MapDocPageAttachmentEndpoints(this RouteGroupBuilder api, StorageOptions limits)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Files, AttachAsync).WithUploadLimits(limits);
        api.MapGet(Entry + "/content", ContentAsync);
        api.MapDelete(Entry, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> AttachAsync(
        Guid projectId, Guid pageId, HttpContext http, DocPageAttachmentService files, CancellationToken cancellationToken)
    {
        if (await UploadForm.ReadAsync(http.Request, cancellationToken) is not { } form)
        {
            DocumentationTelemetry.CountRefusedFile(DocumentationTelemetry.DocPageOwner);
            return ProblemResults.PayloadTooLarge("File too large", "Attachments are limited to 100 MB. Attach a smaller file.");
        }

        if (await UploadForm.FileOfAsync(form, cancellationToken) is not { } upload)
        {
            DocumentationTelemetry.CountRefusedFile(DocumentationTelemetry.DocPageOwner);
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                [UploadForm.FileField] = ["Choose a file to attach."],
            });
        }

        return await files.AttachAsync(http.User.UserId(), projectId, pageId, upload, cancellationToken) switch
        {
            PageFileWrite.Attached attached => Results.Created(attached.File.Url, attached.File),
            var refused => Refusal(refused),
        };
    }

    /// <summary><c>inline</c>, so an image renders beside the text that shows it.</summary>
    internal static async Task<IResult> ContentAsync(
        Guid projectId,
        Guid pageId,
        Guid attachmentId,
        HttpContext http,
        DocPageAttachmentService files,
        CancellationToken cancellationToken) =>
        await files.OpenAsync(http.User.UserId(), projectId, pageId, attachmentId, cancellationToken) is { } download
            ? Downloads.Serve(http, download, Downloads.Inline)
            : Results.NotFound();

    internal static async Task<IResult> DeleteAsync(
        Guid projectId,
        Guid pageId,
        Guid attachmentId,
        HttpContext http,
        DocPageAttachmentService files,
        CancellationToken cancellationToken) =>
        await files.DeleteAsync(http.User.UserId(), projectId, pageId, attachmentId, cancellationToken) switch
        {
            PageFileWrite.Deleted => Results.NoContent(),
            var refused => Refusal(refused),
        };

    /// <summary>The failure half of both writes. A success reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(PageFileWrite outcome) => outcome switch
    {
        PageFileWrite.NotFound => Results.NotFound(),
        PageFileWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to edit documentation pages in this project."),
        PageFileWrite.InUse used => ProblemResults.Conflict(
            "File is in use",
            used.Blocks == 1
                ? "An image block on this page shows this file. Remove or repoint that block first."
                : $"{used.Blocks} image blocks on this page show this file. Remove or repoint them first."),
        _ => throw new InvalidOperationException($"A {outcome.Name} page file write was mapped as a problem."),
    };
}
