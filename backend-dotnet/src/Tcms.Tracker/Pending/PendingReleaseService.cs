using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B6 ports the service.</summary>
internal sealed class PendingReleaseService : IReleaseService
{
    public Task<TrackerGate<IReadOnlyList<ReleaseSummary>>> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B6");

    public Task<TrackerGate<ReleaseOutcome>> CreateAsync(
        Guid userId, Guid projectId, ReleaseInput input, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B6");

    public Task<TrackerGate<ReleaseOutcome>> PublishAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B6");
}
