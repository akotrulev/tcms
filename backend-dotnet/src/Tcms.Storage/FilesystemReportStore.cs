using Microsoft.Extensions.Options;

namespace Tcms.Storage;

/// <summary><see cref="IReportStore"/> over <c>Storage:Reports:Root</c>. Regenerable, so not backup-critical.</summary>
internal sealed class FilesystemReportStore(IOptions<StorageOptions> options) : IReportStore
{
    private readonly BlobRoot blobs = new(options.Value.Reports.Root, "report");

    public Task PutAsync(string key, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken) =>
        blobs.PutAsync(key, bytes, cancellationToken);

    public StoredBlob? Open(string key) => blobs.Open(key);

    public long? Size(string key) => blobs.Size(key);

    public void Delete(string key) => blobs.Delete(key);

    public bool Exists(string key) => blobs.Exists(key);
}
