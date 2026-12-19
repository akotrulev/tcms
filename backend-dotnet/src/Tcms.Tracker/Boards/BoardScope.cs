using BoardColumnStatusRow = Tcms.Tracker.Persistence.BoardColumnStatus;
using BoardRow = Tcms.Tracker.Persistence.Board;

namespace Tcms.Tracker.Boards;

/// <summary>Another board of the project and the statuses it shows.</summary>
internal sealed record BoardReach(Guid BoardId, string BoardName, IReadOnlySet<Guid> StatusIds);

/// <summary>
/// What a card's <c>elsewhere</c> is counted against (021 §2.5): the statuses this board shows, and what each other board
/// shows. A status may be on two boards, so neither is derivable from the other.
/// </summary>
internal sealed record BoardScope(IReadOnlySet<Guid> ClaimedHere, IReadOnlyList<BoardReach> Others)
{
    /// <param name="boards">The project's boards in strip order, which is the order <c>elsewhere</c> lists them in.</param>
    /// <param name="claims">The claims of all of them.</param>
    public static BoardScope Of(Guid boardId, IReadOnlyList<BoardRow> boards, IReadOnlyList<BoardColumnStatusRow> claims)
    {
        var shown = claims.ToLookup(claim => claim.BoardId, claim => claim.StatusId);
        return new BoardScope(
            shown[boardId].ToHashSet(),
            boards
                .Where(board => board.Id != boardId)
                .Select(board => new BoardReach(board.Id, board.Name, shown[board.Id].ToHashSet()))
                .ToList());
    }
}
