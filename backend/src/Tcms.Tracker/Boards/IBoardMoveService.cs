using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>The Java <c>BoardMoveService</c>: a card dropped into a column.</summary>
public interface IBoardMoveService
{
    /// <param name="stackId">The stack of an issue that has none, used only when the column's default status is the <c>DONE</c> role.</param>
    Task<TrackerGate<BoardMoveOutcome>> MoveAsync(
        Guid userId, Guid boardId, string key, Guid toColumnId, Guid? stackId, CancellationToken cancellationToken);
}

/// <summary>The Java <c>BoardMoveService.Outcome</c>.</summary>
public abstract record BoardMoveOutcome
{
    private BoardMoveOutcome()
    {
    }

    public sealed record NotAllowed(string From, string To, IReadOnlyList<string>? Legal = null) : BoardMoveOutcome;

    public sealed record CloseRefused(string Detail) : BoardMoveOutcome;

    public sealed record Moved(CardMoveResult Result) : BoardMoveOutcome;

    /// <summary>A <c>stackId</c> that is none of the project's stacks.</summary>
    public sealed record UnknownStack : BoardMoveOutcome;

    /// <summary>A <c>stackId</c> the release rules refuse (<c>release-wrong-stack</c>, <c>stack-archived</c>).</summary>
    public sealed record PlacementRefused(string Type, string Detail) : BoardMoveOutcome;

    /// <summary>Another write landed on the issue between the read and the save.</summary>
    public sealed record Stale : BoardMoveOutcome;
}
