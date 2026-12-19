using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Workflow;

/// <summary><c>POST /issues/{key}/transitions</c> — the Java <c>TransitionController</c>.</summary>
public static class TransitionEndpoints
{
    public static RouteGroupBuilder MapTransitionEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/issues/{key}/transitions", MoveAsync);
        return api;
    }

    internal static async Task<IResult> MoveAsync(
        string key, TransitionBody? body, HttpContext http, ITransitionService transitions, CancellationToken cancellationToken) =>
        body?.StatusId is { } statusId
            ? Answer(await transitions.MoveAsync(http.User.UserId(), key, statusId, cancellationToken))
            : ProblemResults.BadRequest(FieldErrors.One("statusId", "Name the status to move this issue to."));

    internal static IResult Answer(TrackerGate<TransitionOutcome> gate) => gate switch
    {
        TrackerGate<TransitionOutcome>.Allowed allowed => Answer(allowed.Value),
        TrackerGate<TransitionOutcome>.Denied =>
            ProblemResults.Forbidden("You do not have permission to move issues in this project."),
        _ => Results.NotFound(),
    };

    private static IResult Answer(TransitionOutcome outcome) => outcome switch
    {
        TransitionOutcome.Moved moved => Results.Ok(moved.View),
        TransitionOutcome.UnknownStatus =>
            ProblemResults.BadRequest(FieldErrors.One("statusId", "This project's workflow has no such status.")),
        TransitionOutcome.NotAllowed refused => ProblemResults.Conflict(
            "That move isn't allowed",
            $"This project's workflow does not allow an issue to go from {refused.From} to {refused.To}. Someone who can edit the "
            + "workflow can add that step."),
        // It does not offer to edit the workflow: adding the pair would not make this legal.
        TransitionOutcome.BlockingFromDone refused => ProblemResults.Conflict(
            "Finished work cannot be blocked",
            $"This issue is in {refused.From}, which is a done status, and Blocked is where work waits. Move it back into the flow "
            + "first if it needs more work."),
        // 409, not 403: the caller holds issue:edit, and the project's policy refuses the move.
        TransitionOutcome.CloseRefused refused => ProblemResults.Conflict("This one needs a second person", refused.Detail),
        TransitionOutcome.Stale => ProblemResults.Stale("issue"),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
    };
}
