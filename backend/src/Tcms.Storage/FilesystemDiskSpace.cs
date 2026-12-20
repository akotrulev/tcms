using Microsoft.Extensions.Options;

namespace Tcms.Storage;

/// <summary><see cref="IDiskSpace"/> of the volume <c>Storage:Evidence:Root</c> is on.</summary>
internal sealed class FilesystemDiskSpace(IOptions<StorageOptions> options) : IDiskSpace
{
    private readonly DriveInfo drive = new(Path.GetFullPath(options.Value.Evidence.Root));

    public long FreeBytes => drive.AvailableFreeSpace;

    public long TotalBytes => drive.TotalSize;
}
