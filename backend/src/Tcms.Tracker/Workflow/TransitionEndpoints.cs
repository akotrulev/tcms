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
        TransitionOutcome.NotAllowed refused => TransitionRefusals.NotAllowed(refused.From, refused.To),
        TransitionOutcome.BlockingFromDone refused => TransitionRefusals.BlockingFromDone(refused.From),
        TransitionOutcome.CloseRefused refused => TransitionRefusals.CloseRefused(refused.Detail),
        TransitionOutcome.Stale => ProblemResults.Stale("issue"),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
    };
}
