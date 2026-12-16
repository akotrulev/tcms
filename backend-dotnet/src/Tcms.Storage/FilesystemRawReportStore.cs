using Microsoft.Extensions.Options;

namespace Tcms.Storage;

/// <summary>
/// <see cref="IRawReportStore"/> over <c>Storage:RawReports:Root</c>. Its failures say <c>raw report</c>, not
/// <c>report</c>: this is the root whose loss means a CI upload was not kept while its results were.
/// </summary>
internal sealed class FilesystemRawReportStore(IOptions<StorageOptions> options) : IRawReportStore
{
    private readonly BlobRoot blobs = new(options.Value.RawReports.Root, "raw report");

    public Task PutAsync(string key, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken) =>
        blobs.PutAsync(key, bytes, cancellationToken);

    public StoredBlob? Open(string key) => blobs.Open(key);

    public void Delete(string key) => blobs.Delete(key);

    public bool Exists(string key) => blobs.Exists(key);
}
