using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B6 ports the service.</summary>
internal sealed class PendingReadinessService : IReadinessService
{
    public Task<TrackerGate<ReleaseReadiness>> ReadinessAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B6");
}
