using Tcms.Tenancy;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>HealthRecomputeOnLinksChanged</c>: <c>documentation.links_changed</c> (029's producer) runs one whole-company recompute, which rewrites the
/// <c>case_doc_link</c> mirror and derives <c>unlinked</c> and <c>outdated_spec_changed</c> from it. Registered only when <c>Tcms:CaseHealth:Enabled</c>.
/// </summary>
internal sealed class HealthRecomputeOnLinksChanged(ICaseHealthRecompute recompute) : IOutboxHandler<RecomputeRequest>
{
    public Task HandleAsync(OutboxMessage message, RecomputeRequest payload, CancellationToken cancellationToken) =>
        recompute.RecomputeAsync(HealthTrigger.LinksChanged, cancellationToken);
}
