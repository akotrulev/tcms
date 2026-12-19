using Tcms.Tracker.Boards;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B5 ports the service.</summary>
internal sealed class PendingBoardMoveService : IBoardMoveService
{
    public Task<TrackerGate<BoardMoveOutcome>> MoveAsync(
        Guid userId, Guid boardId, string key, Guid toColumnId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");
}
