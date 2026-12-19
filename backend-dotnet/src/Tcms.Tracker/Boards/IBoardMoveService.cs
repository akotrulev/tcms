using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>The Java <c>BoardMoveService</c>: a card dropped into a column.</summary>
public interface IBoardMoveService
{
    Task<TrackerGate<BoardMoveOutcome>> MoveAsync(
        Guid userId, Guid boardId, string key, Guid toColumnId, CancellationToken cancellationToken);
}

/// <summary>The Java <c>BoardMoveService.Outcome</c>.</summary>
public abstract record BoardMoveOutcome
{
    private BoardMoveOutcome()
    {
    }

    public sealed record NotAllowed(string From, string To) : BoardMoveOutcome;

    public sealed record BlockingFromDone(string From) : BoardMoveOutcome;

    public sealed record CloseRefused(string Detail) : BoardMoveOutcome;

    public sealed record Moved(CardMoveResult Result) : BoardMoveOutcome;

    /// <summary>Another write landed on the issue between the read and the save.</summary>
    public sealed record Stale : BoardMoveOutcome;
}
