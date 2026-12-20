using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using BoardRow = Tcms.Tracker.Persistence.Board;

namespace Tcms.Tracker.Boards;

/// <summary>
/// The Java <c>BoardCardService</c>. Both reads are gated on visibility alone: <c>project:read</c> is every project role's. A WIP
/// breach is reported, never enforced. A board lists what its kind says (<see cref="BoardListing"/>).
/// </summary>
internal sealed class BoardCardService(TcmsDbContext db, ProjectScope scope, ProjectCardsReader reader) : IBoardCardService
{
    public async Task<BoardContents?> ContentsAsync(
        Guid userId, Guid boardId, BoardCardFilter filter, CancellationToken cancellationToken)
    {
        var board = await db.Set<BoardRow>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == boardId, cancellationToken);
        if (board is null || await scope.VisibleAsync(userId, board.ProjectId, cancellationToken) is null)
        {
            return null;
        }

        var facts = await reader.ReadAsync(userId, board.ProjectId, cancellationToken);
        var boards = await db.BoardsOfAsync(board.ProjectId, cancellationToken);
        var claims = await db.ClaimsOfAsync(boards.Select(each => each.Id).ToList(), cancellationToken);
        var columns = await db.ColumnsOfAsync([board.Id], cancellationToken);
        var columnOfStatus = claims.Where(claim => claim.BoardId == board.Id)
            .ToDictionary(claim => claim.StatusId, claim => claim.ColumnId);
        var shownHere = BoardScope.Of(board.Id, boards, claims);
        var axis = BoardViews.SwimlaneOf(board);
        var kind = BoardViews.KindOf(board);

        // A board claims a subset (021 R7): an issue in a status it does not claim is another board's card, not column zero's.
        var cards = facts.Ordered
            .Where(issue => columnOfStatus.ContainsKey(issue.StatusId) && facts.IsListedOn(issue, kind) && facts.Matches(issue, filter))
            .Select(issue => facts.CardOf(issue, columnOfStatus[issue.StatusId], shownHere))
            .ToList();
        return new BoardContents(
            board.Id,
            columns.Select(column => facts.BreachOf(column, columnOfStatus, kind)).OfType<WipBreach>().ToList(),
            BoardLanes.Of(axis, cards, facts),
            facts.OpenReleasesFor(columnOfStatus.Keys),
            axis);
    }

    public async Task<IReadOnlyList<BacklogRow>?> BacklogAsync(
        Guid userId, Guid projectId, BoardCardFilter filter, CancellationToken cancellationToken) =>
        await scope.VisibleAsync(userId, projectId, cancellationToken) is { } project
            ? (await reader.ReadAsync(userId, project.Id, cancellationToken)).Backlog(filter)
            : null;
}
