using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using BoardColumnRow = Tcms.Tracker.Persistence.BoardColumn;
using BoardRow = Tcms.Tracker.Persistence.Board;

namespace Tcms.Tracker.Boards;

/// <summary>
/// The Java <c>BoardMoveService</c>: a card dropped into a column takes the column's default status, through
/// <see cref="ITransitionService"/>, so the board and the issue's page refuse the same moves. There is no <c>board:move</c>: the
/// drop is <c>issue:write</c>. Onto a column that already claims the issue's status nothing is written.
/// </summary>
internal sealed class BoardMoveService(
    TcmsDbContext db,
    ProjectScope scope,
    ITransitionService transitions,
    ProjectCardsReader reader,
    AfterCommit afterCommit,
    ICompanyContext companyContext) : IBoardMoveService
{
    private const string WriteIssue = "issue:write";

    public async Task<TrackerGate<BoardMoveOutcome>> MoveAsync(
        Guid userId, Guid boardId, string key, Guid toColumnId, Guid? stackId, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.BoardMoveSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var gate = await DropAsync(userId, boardId, key, toColumnId, stackId, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, NameOf(gate));
            return gate;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>The board, the column and the issue first: the project to gate against is a property of the stored rows.</summary>
    private async Task<TrackerGate<BoardMoveOutcome>> DropAsync(
        Guid userId, Guid boardId, string key, Guid toColumnId, Guid? stackId, CancellationToken cancellationToken)
    {
        var board = await db.Set<BoardRow>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == boardId, cancellationToken);
        if (board is null)
        {
            return new TrackerGate<BoardMoveOutcome>.Unreachable();
        }

        var column = (await db.ColumnsOfAsync([board.Id], cancellationToken)).SingleOrDefault(each => each.Id == toColumnId);
        var issue = await db.LiveByKeyAsync(key, cancellationToken);
        if (column is null || issue is null || issue.ProjectId != board.ProjectId)
        {
            return new TrackerGate<BoardMoveOutcome>.Unreachable();
        }

        Activity.Current?.SetTag(TelemetryAttributes.ProjectId, board.ProjectId);
        var claims = await db.ClaimsOfAsync([board.Id], cancellationToken);
        if (claims.Any(claim => claim.ColumnId == column.Id && claim.StatusId == issue.StatusId))
        {
            return await scope.GatedAsync(
                userId, board.ProjectId, WriteIssue,
                _ => AnsweredAsync(userId, board, column, key, cancellationToken), cancellationToken);
        }

        return await transitions.MoveAsync(userId, key, column.DefaultStatusId, stackId, cancellationToken) switch
        {
            TrackerGate<TransitionOutcome>.Allowed moved => new TrackerGate<BoardMoveOutcome>.Allowed(
                await MappedAsync(userId, moved.Value, board, column, key, cancellationToken)),
            TrackerGate<TransitionOutcome>.Denied => new TrackerGate<BoardMoveOutcome>.Denied(),
            _ => new TrackerGate<BoardMoveOutcome>.Unreachable(),
        };
    }

    private async Task<BoardMoveOutcome> MappedAsync(
        Guid userId,
        TransitionOutcome outcome,
        BoardRow board,
        BoardColumnRow column,
        string key,
        CancellationToken cancellationToken)
    {
        if (outcome is TransitionOutcome.Moved)
        {
            var answer = await AnsweredAsync(userId, board, column, key, cancellationToken);
            await afterCommit.RunAsync(
                db,
                _ =>
                {
                    Count(answer);
                    return Task.CompletedTask;
                },
                cancellationToken);
            return answer;
        }

        // A column's default is a status it claims, and every claimed status is the project's: board configuration refuses
        // anything else, so no other outcome means the row was written past it.
        var refused = RefusalOf(outcome) ?? throw new InvalidOperationException(
            $"Board column {column.Id} defaults to a status that is not in its project's workflow.");
        if (refused is not BoardMoveOutcome.Stale)
        {
            Count(refused);
        }

        return refused;
    }

    /// <summary>A transition's refusal as the board's own, in the same words; null for an outcome that refuses nothing.</summary>
    internal static BoardMoveOutcome? RefusalOf(TransitionOutcome outcome) => outcome switch
    {
        TransitionOutcome.NotAllowed refused => new BoardMoveOutcome.NotAllowed(refused.From, refused.To, refused.Legal),
        TransitionOutcome.CloseRefused refused => new BoardMoveOutcome.CloseRefused(refused.Detail),
        TransitionOutcome.UnknownStack => new BoardMoveOutcome.UnknownStack(),
        TransitionOutcome.PlacementRefused refused => new BoardMoveOutcome.PlacementRefused(refused.Type, refused.Detail),
        TransitionOutcome.Stale => new BoardMoveOutcome.Stale(),
        _ => null,
    };

    /// <summary>The card as it now stands, read again rather than patched, and the target column's breach.</summary>
    private async Task<BoardMoveOutcome> AnsweredAsync(
        Guid userId, BoardRow board, BoardColumnRow column, string key, CancellationToken cancellationToken)
    {
        var facts = await reader.ReadAsync(userId, board.ProjectId, cancellationToken);
        var boards = await db.BoardsOfAsync(board.ProjectId, cancellationToken);
        var claims = await db.ClaimsOfAsync(boards.Select(each => each.Id).ToList(), cancellationToken);
        var columnOfStatus = claims.Where(claim => claim.BoardId == board.Id)
            .ToDictionary(claim => claim.StatusId, claim => claim.ColumnId);
        var moved = facts.Ordered.Single(issue => issue.IssueKey == key);
        var kind = BoardViews.KindOf(board);
        var card = facts.CardOf(
            moved, columnOfStatus.GetValueOrDefault(moved.StatusId, column.Id), BoardScope.Of(board.Id, boards, claims));
        return new BoardMoveOutcome.Moved(new CardMoveResult(facts.BreachOf(column, columnOfStatus, kind), card));
    }

    private static void Count(BoardMoveOutcome outcome) =>
        TrackerTelemetry.BoardMoves.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, NameOf(outcome)));

    /// <summary>The <c>outcome</c> the span and the counter carry.</summary>
    internal static string NameOf(BoardMoveOutcome outcome) => outcome switch
    {
        BoardMoveOutcome.Moved => "moved",
        BoardMoveOutcome.NotAllowed => "not_allowed",
        BoardMoveOutcome.CloseRefused => "close_refused",
        BoardMoveOutcome.UnknownStack => "unknown_stack",
        BoardMoveOutcome.PlacementRefused => "placement_refused",
        _ => "stale",
    };

    private static string NameOf(TrackerGate<BoardMoveOutcome> gate) => gate switch
    {
        TrackerGate<BoardMoveOutcome>.Allowed allowed => NameOf(allowed.Value),
        TrackerGate<BoardMoveOutcome>.Denied => "denied",
        _ => "unreachable",
    };
}
