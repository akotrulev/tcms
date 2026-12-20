using Tcms.Tenancy;

namespace Tcms.Tracker.DocLinks;

/// <summary>
/// The Java <c>DocLinkRefreshOnLinksChanged</c>: the second consumer of <c>documentation.links_changed</c>. The mirror is rebuilt
/// whole, which is also the only way to notice a removed link.
/// </summary>
internal sealed class DocLinkRefreshOnLinksChanged(IDocLinkProjection projection) : IOutboxHandler<StateChanged>
{
    public Task HandleAsync(OutboxMessage message, StateChanged payload, CancellationToken cancellationToken) =>
        projection.RefreshAsync(cancellationToken);
}
