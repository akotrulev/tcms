using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B5 ports the service.</summary>
internal sealed class PendingBoardCardService : IBoardCardService
{
    public Task<BoardContents?> ContentsAsync(Guid userId, Guid boardId, BoardCardFilter filter, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");

    public Task<IReadOnlyList<BacklogRow>?> BacklogAsync(
        Guid userId, Guid projectId, BoardCardFilter filter, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");
}
