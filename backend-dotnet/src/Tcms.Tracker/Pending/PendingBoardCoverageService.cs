using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B4 ports the service.</summary>
internal sealed class PendingBoardCoverageService : IBoardCoverageService
{
    public Task<BoardCoverage?> CoverageOfAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");
}
