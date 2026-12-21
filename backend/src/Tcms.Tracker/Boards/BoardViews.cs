using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using BoardColumnRow = Tcms.Tracker.Persistence.BoardColumn;
using BoardColumnStatusRow = Tcms.Tracker.Persistence.BoardColumnStatus;
using BoardRow = Tcms.Tracker.Persistence.Board;

namespace Tcms.Tracker.Boards;

/// <summary>A board's rows as the wire writes them. Pure: the rows are read by the caller.</summary>
internal static class BoardViews
{
    public static SwimlaneBy SwimlaneOf(BoardRow board) => ContractEnum.Parse<SwimlaneBy>(board.SwimlaneBy);

    public static BoardKind KindOf(BoardRow board) => ContractEnum.Parse<BoardKind>(board.Kind);

    /// <summary>The configuration document: columns by position, each listing what it claims in workflow order.</summary>
    /// <param name="statuses">The project's statuses in workflow order.</param>
    public static Board Of(
        BoardRow board,
        IReadOnlyList<BoardColumnRow> columns,
        IReadOnlyList<BoardColumnStatusRow> claims,
        IReadOnlyList<IssueStatusRow> statuses)
    {
        var claimed = claims.ToLookup(claim => claim.ColumnId, claim => claim.StatusId);
        return new Board(
            columns.Select(column =>
            {
                var held = claimed[column.Id].ToHashSet();
                return new BoardColumn(
                    column.DefaultStatusId,
                    column.Id,
                    column.Name,
                    column.Position,
                    statuses.Where(status => held.Contains(status.Id)).Select(IssueCatalogue.Ref).ToList(),
                    column.WipLimit);
            }).ToList(),
            board.Id,
            KindOf(board),
            board.Name,
            board.ProjectId,
            SwimlaneOf(board));
    }

    /// <summary>
    /// Statuses in workflow order × boards in strip order (the order <paramref name="boards"/> is given in), and the statuses
    /// no board claims.
    /// </summary>
    public static BoardCoverage Coverage(
        Guid projectId,
        IReadOnlyList<IssueStatusRow> statuses,
        IReadOnlyList<BoardRow> boards,
        IReadOnlyList<BoardColumnRow> columns,
        IReadOnlyList<BoardColumnStatusRow> claims)
    {
        var columnsById = columns.ToDictionary(column => column.Id);
        var claimsByBoard = claims.ToLookup(claim => claim.BoardId);
        var shown = boards
            .SelectMany(board => claimsByBoard[board.Id], (board, claim) => (Board: board, Claim: claim))
            // Columns and claims are two reads: a board rewritten between them leaves a claim with no column to draw.
            .Where(pair => columnsById.ContainsKey(pair.Claim.ColumnId))
            .ToLookup(
                pair => pair.Claim.StatusId,
                pair => new BoardClaim(
                    pair.Board.Id, pair.Board.Name, pair.Claim.ColumnId, columnsById[pair.Claim.ColumnId].Name));
        var rows = statuses
            .Select(status => new BoardCoverageRow(shown[status.Id].ToList(), IssueCatalogue.Ref(status)))
            .ToList();
        return new BoardCoverage(projectId, rows, rows.Where(row => row.Claims.Count == 0).Select(row => row.Status).ToList());
    }
}
