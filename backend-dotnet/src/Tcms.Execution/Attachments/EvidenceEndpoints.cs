using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Storage;

namespace Tcms.Execution.Attachments;

/// <summary>
/// Evidence on a result — the Java <c>EvidenceController</c>. No collection <c>GET</c>: the list is on the execution.
/// </summary>
public static class EvidenceEndpoints
{
    private const string Route = "/projects/{projectId:guid}/runs/{runId:guid}/executions/{executionId:guid}/evidence";
    private const string FileField = "file";
    private const string CaptionField = "caption";
    private const string StepField = "stepId";
    private const string Generic = "application/octet-stream";

    public static RouteGroupBuilder MapEvidenceEndpoints(this RouteGroupBuilder api, StorageOptions limits)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Route, AttachAsync).WithUploadLimits(limits);
        api.MapGet(Route + "/{evidenceId:guid}/content", ContentAsync);
        api.MapDelete(Route + "/{evidenceId:guid}", DeleteAsync);
        return api;
    }

    /// <summary>
    /// The form is read here, not bound (plan 028 D17), so a file over the limit answers the Java's 413 body and not the
    /// framework's.
    /// </summary>
    internal static async Task<IResult> AttachAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        HttpContext http,
        EvidenceService evidence,
        CancellationToken cancellationToken)
    {
        if (!http.Request.HasFormContentType)
        {
            return Invalid(FileField, "Choose a file to attach.");
        }

        IFormCollection form;
        try
        {
            form = await http.Request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return ProblemResults.PayloadTooLarge("File too large", "Evidence files are limited to 10 MB. Attach a smaller file.");
        }

        if (form.Files.GetFile(FileField) is not { Length: > 0 } file)
        {
            return Invalid(FileField, "Choose a file to attach.");
        }

        Guid? stepId = null;
        if (form[StepField].ToString() is { Length: > 0 } sent)
        {
            if (!Guid.TryParse(sent, out var parsed))
            {
                return Invalid(StepField, "Send the step's id.");
            }

            stepId = parsed;
        }

        await using var content = file.OpenReadStream();
        using var buffer = new MemoryStream(checked((int)file.Length));
        await content.CopyToAsync(buffer, cancellationToken);
        var upload = new EvidenceUpload(
            new BlobUpload(
                BlobUpload.SanitizeFilename(file.FileName),
                string.IsNullOrWhiteSpace(file.ContentType) ? Generic : file.ContentType,
                file.Length,
                buffer.ToArray()),
            form.TryGetValue(CaptionField, out var caption) ? caption.ToString() : null,
            stepId);

        return await evidence.AttachAsync(
            http.User.UserId(), projectId, runId, executionId, upload, cancellationToken) switch
        {
            EvidenceWrite.Attached attached => Results.Created(attached.View.Url, attached.View),
            EvidenceWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to attach evidence in this project."),
            var refused => Refusal(refused),
        };
    }

    /// <summary><c>inline</c>, so a screenshot renders beside the step it belongs to.</summary>
    internal static async Task<IResult> ContentAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        Guid evidenceId,
        HttpContext http,
        EvidenceService evidence,
        CancellationToken cancellationToken)
    {
        if (await evidence.OpenAsync(http.User.UserId(), projectId, runId, executionId, evidenceId, cancellationToken)
            is not { } download)
        {
            return Results.NotFound();
        }

        http.Response.ContentLength = download.Blob.Size;
        http.Response.Headers.ContentDisposition = Disposition(download.Filename);
        return Results.Stream(download.Blob.Content, ServedType(download.ContentType));
    }

    internal static async Task<IResult> DeleteAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        Guid evidenceId,
        HttpContext http,
        EvidenceService evidence,
        CancellationToken cancellationToken) =>
        await evidence.DeleteAsync(http.User.UserId(), projectId, runId, executionId, evidenceId, cancellationToken) switch
        {
            EvidenceWrite.Deleted => Results.NoContent(),
            EvidenceWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to remove evidence in this project."),
            EvidenceWrite.NotTheAuthor => ProblemResults.Forbidden(
                "You can only remove evidence you attached. Ask a test lead to remove this one."),
            var refused => Refusal(refused),
        };

    /// <summary>
    /// The filename is a client string in a response header, so it is neutralised. Kestrel refuses a header outside ASCII
    /// with a 500, and a macOS screenshot's name holds U+202F: such a name travels as RFC 6266's <c>filename*</c> beside an
    /// ASCII <c>filename</c>.
    /// </summary>
    internal static string Disposition(string filename)
    {
        var safe = BlobUpload.HeaderSafeFilename(filename);
        if (IsHeaderText(safe))
        {
            return $"inline; filename=\"{safe}\"";
        }

        var header = new ContentDispositionHeaderValue("inline");
        header.SetHttpFileName(safe);
        return header.ToString();
    }

    /// <summary>The stored content type is a client string too: one that cannot be a header is served as generic bytes.</summary>
    internal static string ServedType(string stored) =>
        IsHeaderText(stored) && MediaTypeHeaderValue.TryParse(stored, out var parsed) ? parsed.ToString() : Generic;

    private static bool IsHeaderText(string value) => !value.AsSpan().ContainsAnyExceptInRange(' ', '~');

    /// <summary>The failures both writes word the same way. Anything else reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(EvidenceWrite outcome) => outcome switch
    {
        EvidenceWrite.NotFound => Results.NotFound(),
        EvidenceWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        EvidenceWrite.RunClosed => ProblemResults.Conflict("This run cannot change that way", RunLifecycle.ClosedMessage),
        _ => throw new InvalidOperationException($"A {outcome.Name} evidence write was mapped as a problem."),
    };

    private static ProblemResult Invalid(string field, string message) =>
        ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });
}
