using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Workflow;

/// <summary><c>/projects/{projectId}/workflow</c> — the Java <c>WorkflowController</c>.</summary>
public static class WorkflowEndpoints
{
    private const string Workflow = "/projects/{projectId}/workflow";

    public static RouteGroupBuilder MapWorkflowEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Workflow, GetAsync);
        api.MapPut(Workflow, ReplaceAsync);
        api.MapDelete(Workflow + "/statuses/{statusId}", RemoveStatusAsync);
        return api;
    }

    internal static async Task<IResult> GetAsync(
        Guid projectId, HttpContext http, IWorkflowService workflows, CancellationToken cancellationToken) =>
        await workflows.WorkflowAsync(http.User.UserId(), projectId, cancellationToken) is { } view
            ? Results.Ok(view)
            : Results.NotFound();

    internal static async Task<IResult> ReplaceAsync(
        Guid projectId, [FromBody] WorkflowBody body, HttpContext http, IWorkflowService workflows,
        CancellationToken cancellationToken)
    {
        var (document, errors) = body.Read();
        return document is null
            ? ProblemResults.BadRequest(errors)
            : Answer(await workflows.ReplaceAsync(http.User.UserId(), projectId, document, cancellationToken));
    }

    /// <summary>The destination is in the body, not the query: it is a destructive decision, and a query parameter reads as a filter.</summary>
    internal static async Task<IResult> RemoveStatusAsync(
        Guid projectId, Guid statusId, [FromBody] StatusRemovalBody body, HttpContext http, IWorkflowService workflows,
        CancellationToken cancellationToken) =>
        Answer(await workflows.RemoveStatusAsync(
            http.User.UserId(), projectId, statusId, body.ReassignToStatusId, cancellationToken));

    internal static IResult Answer(TrackerGate<WorkflowOutcome> gate) => gate switch
    {
        TrackerGate<WorkflowOutcome>.Allowed allowed => Answer(allowed.Value),
        TrackerGate<WorkflowOutcome>.Denied =>
            ProblemResults.Forbidden("You do not have permission to change this project's workflow."),
        _ => Results.NotFound(),
    };

    private static IResult Answer(WorkflowOutcome outcome) => outcome switch
    {
        WorkflowOutcome.Replaced replaced => Results.Ok(replaced.View),
        WorkflowOutcome.Removed => Results.NoContent(),
        WorkflowOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        WorkflowOutcome.StatusInUse held => ProblemResults.Conflict(
            "That status still holds work",
            $"{held.Count} {(held.Count == 1 ? "issue is" : "issues are")} in {held.Name}. Remove the status on its own and say "
            + "which status those issues move to."),
        WorkflowOutcome.LastDoneStatus => ProblemResults.Conflict(
            "Keep one status that means done",
            "Every completion figure in the product counts the issues in a done status, so a project needs at least one."),
        WorkflowOutcome.TwoBlockingStatuses both => ProblemResults.Unprocessable(
            "Only one status can be the blocked one",
            $"{string.Join(" and ", both.Names)} are both marked as the status work waits in. Entering it records where the card "
            + "came from, and two of them would make that record ambiguous — pick one."),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
    };
}
