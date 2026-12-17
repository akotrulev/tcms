using System.Text.Json;
using Tcms.Tenancy;

namespace Tcms.Repository.Health.Pending;

/// <summary>
/// Plan 027 Q7's stand-in for B8's <c>HealthRecomputeOnResultsChanged</c> and <c>HealthRecomputeOnLinksChanged</c>: it claims both event types, so an
/// event is delivered to a handler and fails there, with <c>NotImplementedException("B8")</c> on the row, instead of being parked <c>DEAD</c> for want of one.
/// Both events are coalesced signals with no payload to read.
/// </summary>
internal sealed class PendingHealthRecomputeHandler(ICaseHealthRecompute recompute) : IOutboxHandler<JsonElement>
{
    public async Task HandleAsync(OutboxMessage message, JsonElement payload, CancellationToken cancellationToken) =>
        await recompute.RecomputeAsync(cancellationToken);
}
