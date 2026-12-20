using Microsoft.Extensions.Options;

namespace Tcms.Storage;

/// <summary>
/// <see cref="IAttachmentStore"/> over <c>Storage:Evidence:Root</c>. Stateful and backup-critical: no migration
/// brings lost evidence back.
/// </summary>
internal sealed class FilesystemAttachmentStore(IOptions<StorageOptions> options, IDiskSpace disk) : IAttachmentStore
{
    private readonly BlobRoot blobs = new(options.Value.Evidence.Root, "evidence");

    /// <remarks>The floor is read once the bytes are on the disk, so its free space already counts them.</remarks>
    public async Task<StagedBlob> PutStreamAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        var staged = await blobs.StageAsync(key, content, cancellationToken);
        if (disk.Admits(0, options.Value.MinFreePercent))
        {
            return staged;
        }

        staged.Dispose();
        throw new DiskNearlyFullException(disk.FreeBytes, disk.TotalBytes);
    }

    public StoredBlob? Open(string key) => blobs.Open(key);

    public void Delete(string key) => blobs.Delete(key);

    public bool Exists(string key) => blobs.Exists(key);

    public bool Copy(string from, string to) => blobs.Copy(from, to);
}
