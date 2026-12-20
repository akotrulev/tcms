using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Tracker.Workflow;

namespace Tcms.Tracker.Boards;

/// <summary><c>/boards/{boardId}/cards</c> — the Java <c>BoardCardController</c>: a board's cards, and the drag.</summary>
public static class BoardCardEndpoints
{
    private const string Cards = "/boards/{boardId}/cards";

    public static RouteGroupBuilder MapBoardCardEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Cards, CardsAsync);
        api.MapPost(Cards + "/{key}/move", MoveAsync);
        return api;
    }

    internal static async Task<IResult> CardsAsync(
        Guid boardId,
        [AsParameters] BoardCardParameters query,
        HttpContext http,
        IBoardCardService cards,
        CancellationToken cancellationToken)
    {
        if (query.Blocked is not null)
        {
            return ProblemResults.NotImplemented("GET /boards/{boardId}/cards with blocked");
        }

        var (filter, errors) = BoardFilters.Parse(new BacklogParameters(
            query.LabelId, query.AssigneeId, query.EpicKey, query.Level, query.Priority, query.Unparented, null, null));
        if (errors is not null)
        {
            return ProblemResults.BadRequest(errors);
        }

        return await cards.ContentsAsync(http.User.UserId(), boardId, filter, cancellationToken) is { } contents
            ? Results.Ok(contents)
            : Results.NotFound();
    }

    internal static async Task<IResult> MoveAsync(
        Guid boardId,
        string key,
        CardMoveBody body,
        HttpContext http,
        IBoardMoveService moves,
        CancellationToken cancellationToken) =>
        body.StackId is not null
            ? ProblemResults.NotImplemented("POST /boards/{boardId}/cards/{key}/move with stackId")
            : Answer(await moves.MoveAsync(http.User.UserId(), boardId, key, body.ToColumnId ?? Guid.Empty, cancellationToken));

    internal static IResult Answer(TrackerGate<BoardMoveOutcome> gate) => gate switch
    {
        TrackerGate<BoardMoveOutcome>.Allowed allowed => Answer(allowed.Value),
        TrackerGate<BoardMoveOutcome>.Denied =>
            ProblemResults.Forbidden("You do not have permission to move issues in this project."),
        _ => Results.NotFound(),
    };

    private static IResult Answer(BoardMoveOutcome outcome) => outcome switch
    {
        BoardMoveOutcome.Moved moved => Results.Ok(moved.Result),
        BoardMoveOutcome.NotAllowed refused => TransitionRefusals.NotAllowed(refused.From, refused.To),
        BoardMoveOutcome.BlockingFromDone refused => TransitionRefusals.BlockingFromDone(refused.From),
        BoardMoveOutcome.CloseRefused refused => TransitionRefusals.CloseRefused(refused.Detail),
        BoardMoveOutcome.Stale => ProblemResults.Stale("issue"),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
    };
}
