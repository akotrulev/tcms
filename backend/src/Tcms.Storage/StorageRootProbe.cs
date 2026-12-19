using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tcms.Storage;

/// <summary>
/// Makes an unwritable storage root refuse the host's start, as the Java <c>FilesystemBlobStore</c> constructor did when Spring built the
/// beans (plan 027 D8). Each store's <c>BlobRoot</c> creates its directory and writes a file in it as the store is built, so resolving
/// the three stores is the probe: the failure arrives at the deploy, not at the first upload as a 500 on a container that reported
/// healthy.
/// </summary>
/// <remarks>
/// The stores are resolved here, not injected: the probe exists to build them at this moment and has no use for them afterwards, and a
/// constructor parameter nothing reads is the thing it would otherwise have to hide.
/// </remarks>
internal sealed class StorageRootProbe(IServiceProvider services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        services.GetRequiredService<IAttachmentStore>();
        services.GetRequiredService<IReportStore>();
        services.GetRequiredService<IRawReportStore>();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
