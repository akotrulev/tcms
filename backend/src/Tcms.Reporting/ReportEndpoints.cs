using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>
/// The report pipeline over <c>/projects/{projectId}/reports</c> — the Java <c>ReportController</c>: ask for a report, watch it,
/// read it, take it away, and list what the project has asked for.
/// </summary>
public static class ReportEndpoints
{
    private const string Reports = "/projects/{projectId:guid}/reports";

    public static RouteGroupBuilder MapReportEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Reports + "/generate", GenerateAsync);
        api.MapGet(Reports + "/capabilities", CapabilitiesAsync);
        api.MapGet(Reports + "/jobs", ListAsync);
        api.MapGet(Reports + "/jobs/{jobId:guid}", PollAsync);
        api.MapGet(Reports + "/jobs/{jobId:guid}/model", ModelAsync);
        api.MapGet(Reports + "/artifacts/{artifactId:guid}/content", ContentAsync);
        return api;
    }

    internal static async Task<IResult> GenerateAsync(
        Guid projectId, ReportGenerateBody body, HttpContext http, IReportJobService jobs, CancellationToken cancellationToken)
    {
        var key = http.Request.Headers["Idempotency-Key"].ToString().Trim();
        var outcome = await jobs.RequestAsync(
            http.User.UserId(),
            projectId,
            body.DefinitionId,
            body.Type,
            body.Format,
            body.Parameters.ValueKind == JsonValueKind.Undefined ? null : body.Parameters.GetRawText(),
            key.Length == 0 ? null : key,
            cancellationToken);
        return Answer(outcome, projectId, http.Response);
    }

    internal static async Task<IResult> CapabilitiesAsync(
        Guid projectId, HttpContext http, ReportReadService reads, CancellationToken cancellationToken) =>
        Answer(await reads.CapabilitiesAsync(http.User.UserId(), projectId, cancellationToken), Results.Ok, MayNotView());

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, ReportReadService reads, CancellationToken cancellationToken) =>
        Answer(await reads.ListAsync(http.User.UserId(), projectId, cancellationToken), Results.Ok, MayNotView());

    internal static async Task<IResult> PollAsync(
        Guid projectId, Guid jobId, HttpContext http, IReportReadService reads, CancellationToken cancellationToken) =>
        Answer(await reads.PollAsync(http.User.UserId(), projectId, jobId, cancellationToken), Results.Ok, MayNotView());

    // Inline and typed as what it is: a document the client renders, not a file somebody keeps. The 403 of both routes that
    // answer bytes has no body.
    internal static async Task<IResult> ModelAsync(
        Guid projectId, Guid jobId, HttpContext http, ReportReadService reads, CancellationToken cancellationToken) =>
        Answer(
            await reads.OpenModelAsync(http.User.UserId(), projectId, jobId, cancellationToken),
            download => Results.Stream(download.Blob.Content, "application/json"),
            Results.StatusCode(StatusCodes.Status403Forbidden));

    // The filename is made of server-generated values only, so nothing a client sent can reach the header.
    internal static async Task<IResult> ContentAsync(
        Guid projectId, Guid artifactId, HttpContext http, ReportReadService reads, CancellationToken cancellationToken) =>
        Answer(
            await reads.OpenArtifactAsync(http.User.UserId(), projectId, artifactId, cancellationToken),
            download =>
            {
                http.Response.Headers[HeaderNames.ContentDisposition] = $"attachment; filename=\"{download.Filename}\"";
                return Results.Stream(download.Blob.Content, download.ContentType);
            },
            Results.StatusCode(StatusCodes.Status403Forbidden));

    /// <summary>202 for a job queued by this request, 200 for one an earlier request with the same key queued.</summary>
    internal static IResult Answer(ReportJobRequest outcome, Guid projectId, HttpResponse response)
    {
        switch (outcome)
        {
            case ReportJobRequest.Accepted accepted:
                return Results.Accepted(ReportJobViews.JobPath(projectId, accepted.Job.JobId), accepted.Job);
            case ReportJobRequest.Replayed replayed:
                response.Headers[HeaderNames.Location] = ReportJobViews.JobPath(projectId, replayed.Job.JobId);
                return Results.Ok(replayed.Job);
            case ReportJobRequest.Invalid invalid:
                return ProblemResults.BadRequest(invalid.Errors);
            case ReportJobRequest.Forbidden:
                return ProblemResults.Forbidden(ReportPermissions.MayNotGenerate);
            default:
                return Results.NotFound();
        }
    }

    internal static IResult Answer<T>(ReportRead<T> read, Func<T, IResult> found, IResult forbidden) => read switch
    {
        ReportRead<T>.Found answer => found(answer.Value),
        ReportRead<T>.Forbidden => forbidden,
        _ => Results.NotFound(),
    };

    private static ProblemResult MayNotView() => ProblemResults.Forbidden(ReportPermissions.MayNotView);
}
