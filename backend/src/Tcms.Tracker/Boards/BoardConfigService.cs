using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using BoardColumnRow = Tcms.Tracker.Persistence.BoardColumn;
using BoardColumnStatusRow = Tcms.Tracker.Persistence.BoardColumnStatus;
using BoardRow = Tcms.Tracker.Persistence.Board;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Boards;

/// <summary>
/// The Java <c>BoardConfigService</c>. A board owns no work, so dropping a column or a board moves nothing. A status that
/// <em>leaves</em> is repaired by <c>V5</c>'s <c>board_follows_status_removal</c> trigger; one that <em>arrives</em> is
/// claimed here (<see cref="ClaimNewStatusAsync"/>).
/// </summary>
internal sealed class BoardConfigService(
    TcmsDbContext db, ProjectScope scope, ICompanyContext companyContext, IIdGenerator ids) : IBoardConfigService
{
    /// <summary>There is no <c>board:move</c> (roles spec §A3); labels are this key too.</summary>
    private const string Configure = "project:settings";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<IReadOnlyList<BoardSummary>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (await scope.VisibleAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return null;
        }

        var boards = await db.BoardsOfAsync(project.Id, cancellationToken);
        var boardIds = boards.Select(board => board.Id).ToList();
        var columns = (await db.ColumnsOfAsync(boardIds, cancellationToken)).CountBy(column => column.BoardId).ToDictionary();
        var claims = (await db.ClaimsOfAsync(boardIds, cancellationToken)).CountBy(claim => claim.BoardId).ToDictionary();
        return boards
            .Select(board => new BoardSummary(
                columns.GetValueOrDefault(board.Id),
                board.Id,
                BoardViews.KindOf(board),
                board.Name,
                claims.GetValueOrDefault(board.Id),
                BoardViews.SwimlaneOf(board)))
            .ToList();
    }

    public async Task<Board?> BoardAsync(Guid userId, Guid boardId, CancellationToken cancellationToken)
    {
        var board = await db.Set<BoardRow>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == boardId, cancellationToken);
        return board is not null && await scope.VisibleAsync(userId, board.ProjectId, cancellationToken) is not null
            ? await ViewOfAsync(board, cancellationToken)
            : null;
    }

    public Task<TrackerGate<BoardConfigOutcome>> CreateAsync(
        Guid userId, Guid projectId, BoardInput input, CancellationToken cancellationToken) =>
        TracedAsync("create", userId, () => scope.GatedAsync(
            userId, projectId, Configure, project => ApplyCreateAsync(project, input, cancellationToken), cancellationToken));

    public Task<TrackerGate<BoardConfigOutcome>> UpdateAsync(
        Guid userId, Guid boardId, BoardInput input, CancellationToken cancellationToken) =>
        TracedAsync("update", userId, () => OnBoardAsync(
            userId, boardId, (_, board) => ApplyUpdateAsync(board, input, cancellationToken), cancellationToken));

    public Task<TrackerGate<BoardConfigOutcome>> DeleteAsync(Guid userId, Guid boardId, CancellationToken cancellationToken) =>
        TracedAsync("delete", userId, () => OnBoardAsync(
            userId, boardId, (project, board) => ApplyDeleteAsync(project, board, cancellationToken), cancellationToken));

    /// <summary>
    /// A status added to the workflow (Java <c>claimNewStatus</c>), in the caller's transaction. It joins the column that
    /// claims <paramref name="insertedAfterId"/> on every board that shows that neighbour; a board that does not show it
    /// does not show the newcomer. With no neighbour it is a new last column on every board.
    /// </summary>
    internal async Task ClaimNewStatusAsync(
        Guid projectId, IssueStatusRow created, Guid? insertedAfterId, CancellationToken cancellationToken)
    {
        var boards = await db.BoardsOfAsync(projectId, cancellationToken);
        var boardIds = boards.Select(board => board.Id).ToList();
        var columns = (await db.ColumnsOfAsync(boardIds, cancellationToken)).ToLookup(column => column.BoardId);
        var claims = (await db.ClaimsOfAsync(boardIds, cancellationToken)).ToLookup(claim => claim.BoardId);
        foreach (var board in boards)
        {
            Guid columnId;
            if (insertedAfterId is { } neighbour)
            {
                if (claims[board.Id].FirstOrDefault(claim => claim.StatusId == neighbour) is not { } held)
                {
                    continue;
                }

                columnId = held.ColumnId;
            }
            else
            {
                var last = columns[board.Id].Select(column => (int?)column.Position).Max();
                var column = BoardColumnRow.Create(
                    ids.NewId(), CompanyId, board.Id, created.Name, last + 1 ?? 0, null, created.Id);
                db.Add(column);
                columnId = column.Id;
            }

            db.Add(BoardColumnStatusRow.Claim(CompanyId, board.Id, columnId, created.Id));
        }

        // Saved now: a second arriving status may name this one as its neighbour, and EF does not flush before a query.
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The board first, then the gate on the project that owns it: an id that names no board cannot be told 403 without
    /// inventing which project it failed on.
    /// </summary>
    private async Task<TrackerGate<BoardConfigOutcome>> OnBoardAsync(
        Guid userId,
        Guid boardId,
        Func<ProjectEntity, BoardRow, Task<BoardConfigOutcome>> write,
        CancellationToken cancellationToken) =>
        await db.Set<BoardRow>().SingleOrDefaultAsync(row => row.Id == boardId, cancellationToken) is { } board
            ? await scope.GatedAsync(userId, board.ProjectId, Configure, project => write(project, board), cancellationToken)
            : new TrackerGate<BoardConfigOutcome>.Unreachable();

    /// <summary>A created board goes to the right of every board the project has; positions are not unique, so not a count.</summary>
    private async Task<BoardConfigOutcome> ApplyCreateAsync(
        ProjectEntity project, BoardInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (await RefusalAsync(project.Id, input, cancellationToken) is { } refused)
        {
            return refused;
        }

        var last = await db.Set<BoardRow>()
            .Where(board => board.ProjectId == project.Id)
            .MaxAsync(board => (int?)board.Position, cancellationToken);
        var board = BoardRow.Create(
            ids.NewId(), CompanyId, project.Id, input.Name.Trim(), input.SwimlaneBy, last + 1 ?? 0);
        db.Add(board);
        await db.SaveChangesAsync(cancellationToken);
        return await StoredAsync(board, input, transaction, cancellationToken);
    }

    private async Task<BoardConfigOutcome> ApplyUpdateAsync(BoardRow board, BoardInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (await RefusalAsync(board.ProjectId, input, cancellationToken) is { } refused)
        {
            return refused;
        }

        // The board row before its columns: it takes the row lock, and a writer who lost the race stops here.
        board.Redefine(input.Name.Trim(), input.SwimlaneBy);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new BoardConfigOutcome.Stale();
        }

        return await StoredAsync(board, input, transaction, cancellationToken);
    }

    private async Task<BoardConfigOutcome> ApplyDeleteAsync(
        ProjectEntity project, BoardRow board, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (await db.Set<BoardRow>().CountAsync(row => row.ProjectId == project.Id, cancellationToken) <= 1)
        {
            return new BoardConfigOutcome.Unprocessable(
                "A project keeps at least one board",
                $"This is the only board over {project.Name}. A project with no board has no board view at all, and no issue "
                + "is on this one — a board is a view of the project's work and owns none of it.");
        }

        db.Remove(board);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new BoardConfigOutcome.Stale();
        }

        await transaction.CommitAsync(cancellationToken);
        return new BoardConfigOutcome.Deleted();
    }

    private async Task<BoardConfigOutcome.Unprocessable?> RefusalAsync(
        Guid projectId, BoardInput input, CancellationToken cancellationToken) =>
        BoardRules.Refusal(
            input,
            (await db.WorkflowStatusesAsync(projectId, cancellationToken)).ToDictionary(status => status.Id, status => status.Name));

    /// <summary>
    /// The submitted columns over the stored ones: an id that matches is kept, the rest are deleted or created, the array
    /// index is the position. Claims go first and come back last, because each names a column.
    /// </summary>
    private async Task<BoardConfigOutcome> StoredAsync(
        BoardRow board, BoardInput input, WriteTransaction transaction, CancellationToken cancellationToken)
    {
        await db.Set<BoardColumnStatusRow>().Where(claim => claim.BoardId == board.Id).ExecuteDeleteAsync(cancellationToken);
        var stored = await db.Set<BoardColumnRow>()
            .Where(column => column.BoardId == board.Id)
            .ToDictionaryAsync(column => column.Id, cancellationToken);
        var kept = input.Columns.Select(column => column.Id).OfType<Guid>().Where(stored.ContainsKey).ToHashSet();
        db.RemoveRange(stored.Values.Where(column => !kept.Contains(column.Id)));
        var parked = -1;
        foreach (var id in kept)
        {
            stored[id].Park(parked--);
        }

        await db.SaveChangesAsync(cancellationToken);
        for (var position = 0; position < input.Columns.Count; position++)
        {
            var submitted = input.Columns[position];
            var name = submitted.Name.Trim();
            Guid columnId;
            if (submitted.Id is { } id && kept.Contains(id))
            {
                stored[id].Redefine(name, position, submitted.WipLimit, submitted.DefaultStatusId);
                columnId = id;
            }
            else
            {
                var column = BoardColumnRow.Create(
                    ids.NewId(), CompanyId, board.Id, name, position, submitted.WipLimit, submitted.DefaultStatusId);
                db.Add(column);
                columnId = column.Id;
            }

            foreach (var statusId in submitted.StatusIds)
            {
                db.Add(BoardColumnStatusRow.Claim(CompanyId, board.Id, columnId, statusId));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        var view = await ViewOfAsync(board, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BoardConfigOutcome.Written(view);
    }

    private async Task<Board> ViewOfAsync(BoardRow board, CancellationToken cancellationToken) =>
        BoardViews.Of(
            board,
            await db.ColumnsOfAsync([board.Id], cancellationToken),
            await db.ClaimsOfAsync([board.Id], cancellationToken),
            await db.WorkflowStatusesAsync(board.ProjectId, cancellationToken));

    private async Task<TrackerGate<BoardConfigOutcome>> TracedAsync(
        string operation, Guid userId, Func<Task<TrackerGate<BoardConfigOutcome>>> write)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.BoardWriteSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.OperationTag, operation);
        try
        {
            var gate = await write();
            activity?.SetTag(TelemetryAttributes.Outcome, OutcomeName(gate));
            return gate;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    internal static string OutcomeName(TrackerGate<BoardConfigOutcome> gate) => gate switch
    {
        TrackerGate<BoardConfigOutcome>.Allowed { Value: BoardConfigOutcome.Written } => "written",
        TrackerGate<BoardConfigOutcome>.Allowed { Value: BoardConfigOutcome.Deleted } => "deleted",
        TrackerGate<BoardConfigOutcome>.Allowed { Value: BoardConfigOutcome.Stale } => "stale",
        TrackerGate<BoardConfigOutcome>.Allowed => "unprocessable",
        TrackerGate<BoardConfigOutcome>.Denied => "denied",
        _ => "unreachable",
    };
}
