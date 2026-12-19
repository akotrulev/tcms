using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B5 ports the service.</summary>
internal sealed class PendingRankService : IRankService
{
    public Task<TrackerGate<RankOutcome>> PlaceAsync(Guid userId, string key, RankInput input, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");
}
