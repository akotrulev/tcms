using Microsoft.Extensions.Options;

namespace Tcms.Storage.UnitTests;

/// <summary>The attachment store over a disk with room, and a write in one call for the tests that only need the bytes to be there.</summary>
internal static class Staging
{
    public static FilesystemAttachmentStore Attachments(IOptions<StorageOptions> options) => new(options, new FakeDisk(100, () => 100));

    public static async Task PutAsync(this IAttachmentStore store, string key, byte[] bytes, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream(bytes);
        using var staged = await store.PutStreamAsync(key, content, cancellationToken);
        staged.Publish();
    }
}
