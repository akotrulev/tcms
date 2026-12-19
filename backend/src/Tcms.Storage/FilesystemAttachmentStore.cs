using Microsoft.Extensions.Options;

namespace Tcms.Storage;

/// <summary>
/// <see cref="IAttachmentStore"/> over <c>Storage:Evidence:Root</c>. Stateful and backup-critical: no migration
/// brings lost evidence back.
/// </summary>
internal sealed class FilesystemAttachmentStore(IOptions<StorageOptions> options) : IAttachmentStore
{
    private readonly BlobRoot blobs = new(options.Value.Evidence.Root, "evidence");

    public Task PutAsync(string key, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken) =>
        blobs.PutAsync(key, bytes, cancellationToken);

    public StoredBlob? Open(string key) => blobs.Open(key);

    public void Delete(string key) => blobs.Delete(key);

    public bool Exists(string key) => blobs.Exists(key);

    public bool Copy(string from, string to) => blobs.Copy(from, to);
}
