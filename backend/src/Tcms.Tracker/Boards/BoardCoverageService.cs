using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.Boards;

/// <summary>
/// The Java <c>BoardCoverageService</c>. Gated on visibility alone: <c>project:read</c> is held by every project role, so a 403
/// arm would be unreachable.
/// </summary>
internal sealed class BoardCoverageService(TcmsDbContext db, ProjectScope scope) : IBoardCoverageService
{
    public async Task<BoardCoverage?> CoverageOfAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (await scope.VisibleAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return null;
        }

        var boards = await db.BoardsOfAsync(project.Id, cancellationToken);
        var boardIds = boards.Select(board => board.Id).ToList();
        return BoardViews.Coverage(
            project.Id,
            await db.WorkflowStatusesAsync(project.Id, cancellationToken),
            boards,
            await db.ColumnsOfAsync(boardIds, cancellationToken),
            await db.ClaimsOfAsync(boardIds, cancellationToken));
    }
}
