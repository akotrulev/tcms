using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B4 ports the service.</summary>
internal sealed class PendingBoardConfigService : IBoardConfigService
{
    public Task<IReadOnlyList<BoardSummary>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<Board?> BoardAsync(Guid userId, Guid boardId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<TrackerGate<BoardConfigOutcome>> CreateAsync(
        Guid userId, Guid projectId, BoardInput input, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<TrackerGate<BoardConfigOutcome>> UpdateAsync(
        Guid userId, Guid boardId, BoardInput input, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<TrackerGate<BoardConfigOutcome>> DeleteAsync(Guid userId, Guid boardId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");
}
