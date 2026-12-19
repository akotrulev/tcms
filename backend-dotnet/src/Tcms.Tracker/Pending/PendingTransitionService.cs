
namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B3 ports the service.</summary>
internal sealed class PendingTransitionService : ITransitionService
{
    public Task<TrackerGate<TransitionOutcome>> MoveAsync(
        Guid userId, string key, Guid targetStatusId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B3");
}
