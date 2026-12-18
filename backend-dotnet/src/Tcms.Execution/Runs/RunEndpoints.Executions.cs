using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Execution.Executions;
using Tcms.Http;

namespace Tcms.Execution.Runs;

/// <summary>The executions of a run: reading one, recording its verdict, and handing rows out.</summary>
public static partial class RunEndpoints
{
    private const string Executions = Run + "/executions";
    private const string Execution = Executions + "/{executionId:guid}";
    private const string AssignAction = "work runs in this project, so you cannot change who a case is assigned to";

    private static void MapExecutions(RouteGroupBuilder api)
    {
        api.MapGet(Execution, ExecutionAsync);
        api.MapPatch(Execution, RecordAsync);
        api.MapPut(Execution + "/assignee", AssignAsync);
        api.MapPost(Executions + "/bulk", BulkAssignAsync);
    }

    internal static async Task<IResult> ExecutionAsync(
        Guid projectId, Guid runId, Guid executionId, HttpContext http, ExecutionService executions, CancellationToken cancellationToken) =>
        await executions.FindAsync(http.User.UserId(), projectId, runId, executionId, cancellationToken) is { } execution
            ? Results.Ok(execution)
            : Results.NotFound();

    /// <summary>A malformed <c>If-Match</c> is a 400, not a 409: reloading and retrying could never succeed.</summary>
    internal static async Task<IResult> RecordAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        ExecutionResultBody body,
        HttpContext http,
        ExecutionService executions,
        CancellationToken cancellationToken)
    {
        if (!IfMatch.TryParse(http.Request.Headers.IfMatch.ToString(), out var expected))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["If-Match"] = ["Send the execution's lockVersion as the If-Match header, or omit the header."],
            });
        }

        var outcome = await executions.RecordAsync(
            http.User.UserId(), projectId, runId, executionId, body, expected, cancellationToken);
        return outcome switch
        {
            ExecutionWrite.Updated updated => Results.Ok(updated.View),
            ExecutionWrite.Forbidden { Amending: true } => ProblemResults.Forbidden(
                "A result has already been recorded here, and you do not have permission to change one."),
            ExecutionWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to record results in this project."),
            ExecutionWrite.NotExecuting => ProblemResults.Forbidden(
                "Recording a result here is part of executing the run by hand, which this credential may not do. "
                + "Post an automated suite's results to the ingestion endpoint instead."),
            ExecutionWrite.RunClosed => RunClosed(RunLifecycle.ClosedMessage),
            var refused => Refusal(refused),
        };
    }

    internal static async Task<IResult> AssignAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        ExecutionAssigneeBody body,
        HttpContext http,
        ExecutionAssignmentService assignments,
        CancellationToken cancellationToken) =>
        Handed(await assignments.AssignAsync(http.User.UserId(), projectId, runId, executionId, body, cancellationToken));

    internal static async Task<IResult> BulkAssignAsync(
        Guid projectId,
        Guid runId,
        BulkAssignBody body,
        HttpContext http,
        ExecutionBulkAssignService assignments,
        CancellationToken cancellationToken) =>
        Handed(await assignments.AssignAsync(http.User.UserId(), projectId, runId, body, cancellationToken));

    /// <summary>The two assignment operations: one key, one freeze, one sentence each.</summary>
    private static IResult Handed(ExecutionWrite outcome) => outcome switch
    {
        ExecutionWrite.Updated updated => Results.Ok(updated.View),
        ExecutionWrite.BulkAssigned assigned => Results.Ok(assigned.Result),
        ExecutionWrite.Forbidden => ProblemResults.Forbidden($"You do not have permission to {AssignAction}."),
        ExecutionWrite.RunClosed => RunClosed(
            "This run has ended, so its checklist can no longer be reorganised. Reopen the run to make changes."),
        _ => Refusal(outcome),
    };

    private static ProblemResult RunClosed(string detail) => ProblemResults.Conflict("This run cannot change that way", detail);

    /// <summary>The failures every execution write words the same way. A success reaching it is a call site that routed wrongly.</summary>
    private static IResult Refusal(ExecutionWrite outcome) => outcome switch
    {
        ExecutionWrite.NotFound => Results.NotFound(),
        ExecutionWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        ExecutionWrite.Stale => ProblemResults.Conflict(
            "Someone else recorded a result first", "Reload the execution to see their result before recording yours."),
        _ => throw new InvalidOperationException($"A {outcome.Name} execution write was mapped as a problem."),
    };
}
