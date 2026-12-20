using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Execution.Ingestion;

/// <summary>A project's CI ingestions — the Java <c>IngestionController</c>.</summary>
public static class IngestionEndpoints
{
    private const string Jobs = "/projects/{projectId:guid}/ingestions";
    private const string Job = Jobs + "/{jobId:guid}";
    private const string IdempotencyKey = "Idempotency-Key";

    public static RouteGroupBuilder MapIngestionEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Jobs, ListAsync);
        api.MapPost(Jobs, IngestAsync);
        api.MapGet(Job, DetailAsync);
        api.MapGet(Job + "/report", ReportAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, IngestionReadService history, CancellationToken cancellationToken) =>
        await history.ListAsync(http.User.UserId(), projectId, cancellationToken) is { } jobs
            ? Results.Ok(jobs)
            : Results.NotFound();

    internal static async Task<IResult> DetailAsync(
        Guid projectId, Guid jobId, HttpContext http, IngestionReadService history, CancellationToken cancellationToken) =>
        await history.FindOneAsync(http.User.UserId(), projectId, jobId, cancellationToken) is { } job
            ? Results.Ok(job)
            : Results.NotFound();

    /// <summary><c>inline</c>: the file is opened to check a test name against what the binder says.</summary>
    internal static async Task<IResult> ReportAsync(
        Guid projectId, Guid jobId, HttpContext http, IngestionReadService history, CancellationToken cancellationToken)
    {
        if (await history.OpenReportAsync(http.User.UserId(), projectId, jobId, cancellationToken) is not { } download)
        {
            return Results.NotFound();
        }

        http.Response.ContentLength = download.Blob.Size;
        http.Response.Headers.ContentDisposition = $"inline; filename=\"{download.Filename}\"";
        return Results.Stream(download.Blob.Content, download.ContentType);
    }

    /// <summary>201 when ingested; 200 on a replay of the key, with no <c>Location</c>: nothing was created.</summary>
    internal static async Task<IResult> IngestAsync(
        Guid projectId, IngestionBody? body, HttpContext http, IngestionService ingestion, CancellationToken cancellationToken)
    {
        var key = http.Request.Headers[IdempotencyKey].ToString();
        return await ingestion.IngestAsync(http.User.UserId(), projectId, body, key, cancellationToken) switch
        {
            IngestionWrite.Ingested ingested =>
                Results.Created($"/api/v1/projects/{projectId:D}/ingestions/{ingested.View.Id:D}", ingested.View),
            IngestionWrite.Replayed replayed => Results.Ok(replayed.View),
            var refused => Refusal(refused),
        };
    }

    internal static IResult Refusal(IngestionWrite outcome) => outcome switch
    {
        IngestionWrite.NotFound => Results.NotFound(),
        IngestionWrite.Forbidden => ProblemResults.Forbidden("This credential may not record results in this project."),
        IngestionWrite.Invalid invalid =>
            ProblemResults.BadRequest("Validation failed", "That report could not be ingested.", invalid.Errors),
        IngestionWrite.RunClosed => ProblemResults.Conflict(
            "The run has ended", "That run is closed, so its results are frozen. Reopen it to post more."),
        IngestionWrite.Stale => ProblemResults.Stale("run"),
        _ => throw new InvalidOperationException($"A {outcome.Name} ingestion was mapped as a problem."),
    };
}
