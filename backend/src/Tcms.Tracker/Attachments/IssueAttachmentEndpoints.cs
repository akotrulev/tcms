using System.Collections.Frozen;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Storage;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The files of an issue under <c>/issues/{key}/attachments</c>. No collection <c>GET</c>: the list is <c>Issue.attachments</c>.
/// </summary>
public static class IssueAttachmentEndpoints
{
    private const string Attachments = "/issues/{key}/attachments";
    private const string Entry = Attachments + "/{attachmentId:guid}";
    private const string Inline = "inline";
    private const string AsDownload = "attachment";

    /// <summary>What a browser would run in this origin if it rendered it, by declared type and by name (plan 035 §2).</summary>
    private static readonly FrozenSet<string> RunnableTypes = new[]
    {
        "text/html", "image/svg+xml", "application/xml", "text/xml", "application/xhtml+xml",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] RunnableExtensions = [".html", ".htm", ".svg", ".xml", ".xhtml"];

    public static RouteGroupBuilder MapIssueAttachmentEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Attachments, AttachAsync);
        api.MapDelete(Entry, RemoveAsync);
        api.MapGet(Entry + "/content", ContentAsync);
        return api;
    }

    internal static async Task<IResult> AttachAsync(
        string key, AttachDraftsBody? body, HttpContext http, IssueAttachmentService files, CancellationToken cancellationToken) =>
        Answer(await files.AttachAsync(http.User.UserId(), key, body?.DraftIds, cancellationToken));

    internal static async Task<IResult> RemoveAsync(
        string key, Guid attachmentId, HttpContext http, IssueAttachmentService files, CancellationToken cancellationToken) =>
        Answer(await files.RemoveAsync(http.User.UserId(), key, attachmentId, cancellationToken));

    /// <summary>
    /// The bytes, seekable by <c>Range</c>. Every answer is sandboxed and unsniffable; what could run is sent as a download.
    /// </summary>
    internal static async Task<IResult> ContentAsync(
        string key, Guid attachmentId, HttpContext http, IssueAttachmentService files, CancellationToken cancellationToken) =>
        await files.OpenAsync(http.User.UserId(), key, attachmentId, cancellationToken) is { } download
            ? Serve(http, download)
            : Results.NotFound();

    internal static IResult Serve(HttpContext http, IssueFileDownload download)
    {
        var headers = http.Response.Headers;
        headers.ContentDisposition = DownloadHeaders.Disposition(
            DispositionOf(download.ContentType, download.Filename), download.Filename);
        headers.XContentTypeOptions = "nosniff";
        headers.ContentSecurityPolicy = "sandbox";
        return Results.File(
            download.Blob.Content, DownloadHeaders.ServedType(download.ContentType), enableRangeProcessing: true);
    }

    /// <summary><c>attachment</c> when the declared type or the filename could run, else <c>inline</c>.</summary>
    internal static string DispositionOf(string contentType, string filename)
    {
        var declared = contentType.Split(';', 2)[0].Trim();
        return RunnableTypes.Contains(declared)
            || RunnableExtensions.Any(extension => filename.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                ? AsDownload
                : Inline;
    }

    internal static IResult Answer(TrackerGate<DraftClaim> gate) => gate switch
    {
        TrackerGate<DraftClaim>.Allowed { Value: DraftClaim.Attached attached } => Results.Ok(attached.View),
        TrackerGate<DraftClaim>.Allowed { Value: DraftClaim.Invalid invalid } => ProblemResults.BadRequest(invalid.Errors),
        TrackerGate<DraftClaim>.Allowed { Value: DraftClaim.NotYourDraft } => ProblemResults.NotYourDraft(),
        TrackerGate<DraftClaim>.Denied =>
            ProblemResults.Forbidden("You do not have permission to add files to issues in this project."),
        _ => Results.NotFound(),
    };

    internal static IResult Answer(FileRemoval removal) => removal switch
    {
        FileRemoval.Removed => Results.NoContent(),
        FileRemoval.Forbidden => ProblemResults.Forbidden("You do not have permission to remove this file."),
        FileRemoval.Frozen => ProblemResults.ReleaseFrozen("That file is evidence of a closed release, so it stays."),
        FileRemoval.Logged => ProblemResults.FindingLogged(),
        _ => Results.NotFound(),
    };
}
