using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The Java <c>ReadinessService</c>: whether a release is done and proven.</summary>
public interface IReadinessService
{
    Task<TrackerGate<ReleaseReadiness>> ReadinessAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken);
}
