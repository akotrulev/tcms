using Tcms.Tenancy;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>HealthRecomputeOnResultsChanged</c>: <c>execution.results_changed</c> (028's producer) runs one whole-company recompute, so a result posted
/// shows in the signals within one outbox interval and not within the hour. Registered only when <c>Tcms:CaseHealth:Enabled</c>; an event of this type
/// with no handler is parked, as the Java's is.
/// </summary>
internal sealed class HealthRecomputeOnResultsChanged(ICaseHealthRecompute recompute) : IOutboxHandler<RecomputeRequest>
{
    public Task HandleAsync(OutboxMessage message, RecomputeRequest payload, CancellationToken cancellationToken) =>
        recompute.RecomputeAsync(HealthTrigger.ResultsChanged, cancellationToken);
}
