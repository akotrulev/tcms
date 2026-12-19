using Tcms.Tenancy;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>FactRefreshOnResultsChanged</c>: <c>execution.results_changed</c> refreshes the fact log and then the rollups, so
/// a recorded result shows within one outbox interval rather than within the schedule's. Registered only when
/// <c>Tcms:Reporting:Enabled</c>. Both refreshes are idempotent, as a redelivery needs.
/// </summary>
internal sealed class FactRefreshOnResultsChanged(IExecutionFactRefresh facts, IRollupRefresh rollups)
    : IOutboxHandler<ResultsChanged>
{
    public async Task HandleAsync(OutboxMessage message, ResultsChanged payload, CancellationToken cancellationToken)
    {
        await facts.RefreshAsync(cancellationToken);
        await rollups.RefreshAsync(cancellationToken);
    }
}
