using Microsoft.Extensions.DependencyInjection;
using Tcms.Tracker;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The tracker's two mirrors, refreshed for one company on the .NET host. The shared host's clock is frozen and its worker does not
/// deliver for a test, so a test refreshes for itself (plan 029 D17).
/// </summary>
public sealed class TrackerProjections(TcmsAppFactory host)
{
    public Task<int> RefreshIssueFactsAsync(Guid companyId, CancellationToken cancellationToken) =>
        new HostUnitOfWork(host).RunAsync(
            companyId, services => services.GetRequiredService<IIssueFactProjection>().RefreshAsync(cancellationToken), cancellationToken);

    public Task<int> RefreshDocLinksAsync(Guid companyId, CancellationToken cancellationToken) =>
        new HostUnitOfWork(host).RunAsync(
            companyId, services => services.GetRequiredService<IDocLinkProjection>().RefreshAsync(cancellationToken), cancellationToken);
}
