using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Execution.Runs;

/// <summary>
/// A project's test runs and their executions — the Java <c>RunController</c>. The gates are
/// the services' (<see cref="ProjectScope"/>): 404, never 403, for a project the caller cannot see, and a 403 that names the
/// action and no permission key.
/// </summary>
public static partial class RunEndpoints
{
    private const string Runs = "/projects/{projectId:guid}/runs";
    private const string Run = Runs + "/{runId:guid}";
    private const string IdempotencyKey = "Idempotency-Key";
    private const string CreateAction = "create runs in this project";

    public static RouteGroupBuilder MapRunEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Runs, ListAsync);
        api.MapPost(Runs, CreateAsync);
        api.MapGet(Run, DetailAsync);
        api.MapPost(Run + "/clone", CloneAsync);
        api.MapPut(Run + "/status", SetStatusAsync);
        MapExecutions(api);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, Guid? planId, string? releaseVersion, HttpContext http, RunService runs, CancellationToken cancellationToken) =>
        await runs.ListAsync(http.User.UserId(), projectId, planId, releaseVersion, cancellationToken) is { } list
            ? Results.Ok(list)
            : Results.NotFound();

    internal static async Task<IResult> DetailAsync(
        Guid projectId, Guid runId, HttpContext http, RunService runs, CancellationToken cancellationToken) =>
        await runs.FindOneAsync(http.User.UserId(), projectId, runId, cancellationToken) is { } run
            ? Results.Ok(run)
            : Results.NotFound();

    /// <summary>A replayed <c>Idempotency-Key</c> answers 200 with the run it made, and no <c>Location</c>: nothing was created.</summary>
    internal static async Task<IResult> CreateAsync(
        Guid projectId, RunWriteBody body, HttpContext http, RunCreateService creates, CancellationToken cancellationToken) =>
        Made(projectId, await creates.CreateAsync(http.User.UserId(), projectId, body, KeyOf(http), clonedFrom: null, cancellationToken));

    /// <summary>The create's statuses, since a clone is a create.</summary>
    internal static async Task<IResult> CloneAsync(
        Guid projectId, Guid runId, RunCloneBody body, HttpContext http, RunCloneService clones, CancellationToken cancellationToken) =>
        Made(projectId, await clones.CloneAsync(http.User.UserId(), projectId, runId, body, KeyOf(http), cancellationToken));

    internal static async Task<IResult> SetStatusAsync(
        Guid projectId, Guid runId, RunStatusBody body, HttpContext http, RunStatusService statuses, CancellationToken cancellationToken) =>
        await statuses.SetStatusAsync(http.User.UserId(), projectId, runId, body, cancellationToken) switch
        {
            RunWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "end or reopen runs in this project"),
        };

    /// <summary>The failure half of every run write. A success reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(RunWrite outcome, string action) => outcome switch
    {
        RunWrite.NotFound => Results.NotFound(),
        RunWrite.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        RunWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        RunWrite.Gated gated => ProblemResults.Conflict("This run needs approved cases", gated.Message),
        RunWrite.Refused refused => ProblemResults.Conflict("This run cannot change that way", refused.Message),
        _ => throw new InvalidOperationException($"A {outcome.Name} run write was mapped as a problem."),
    };

    private static string? KeyOf(HttpContext http)
    {
        var key = http.Request.Headers[IdempotencyKey].ToString().Trim();
        return key.Length == 0 ? null : key;
    }

    private static IResult Made(Guid projectId, RunWrite outcome) => outcome switch
    {
        RunWrite.Created created => Results.Created($"/api/v1/projects/{projectId:D}/runs/{created.View.Id:D}", created.View),
        RunWrite.Replayed replayed => Results.Ok(replayed.View),
        _ => Refusal(outcome, CreateAction),
    };
}
