using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using BoardColumnRow = Tcms.Tracker.Persistence.BoardColumn;
using BoardColumnStatusRow = Tcms.Tracker.Persistence.BoardColumnStatus;
using BoardRow = Tcms.Tracker.Persistence.Board;

namespace Tcms.Tracker.Boards;

/// <summary>The board queries the configuration and the coverage matrix share, each in the Java repositories' order.</summary>
internal static class BoardReads
{
    /// <summary>The project's boards, left to right in the Work strip.</summary>
    public static Task<List<BoardRow>> BoardsOfAsync(this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        db.Set<BoardRow>().AsNoTracking()
            .Where(board => board.ProjectId == projectId)
            .OrderBy(board => board.Position).ThenBy(board => board.Name)
            .ToListAsync(cancellationToken);

    public static Task<List<BoardColumnRow>> ColumnsOfAsync(
        this TcmsDbContext db, IReadOnlyCollection<Guid> boardIds, CancellationToken cancellationToken) =>
        db.Set<BoardColumnRow>().AsNoTracking()
            .Where(column => boardIds.Contains(column.BoardId))
            .OrderBy(column => column.Position)
            .ToListAsync(cancellationToken);

    public static Task<List<BoardColumnStatusRow>> ClaimsOfAsync(
        this TcmsDbContext db, IReadOnlyCollection<Guid> boardIds, CancellationToken cancellationToken) =>
        db.Set<BoardColumnStatusRow>().AsNoTracking()
            .Where(claim => boardIds.Contains(claim.BoardId))
            .ToListAsync(cancellationToken);

    /// <summary>The project's statuses in workflow order.</summary>
    public static Task<List<IssueStatusRow>> WorkflowStatusesAsync(
        this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        db.Set<IssueStatusRow>().AsNoTracking()
            .Where(status => status.ProjectId == projectId)
            .OrderBy(status => status.Position).ThenBy(status => status.Id)
            .ToListAsync(cancellationToken);
}
