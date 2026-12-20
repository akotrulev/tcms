namespace Tcms.Storage;

/// <summary>
/// An upload that would leave, or has left, the disk under <see cref="StorageOptions.MinFreePercent"/>. The host answers it
/// <c>507 disk-nearly-full</c>; nothing was stored.
/// </summary>
public sealed class DiskNearlyFullException : Exception
{
    public DiskNearlyFullException(long freeBytes, long totalBytes)
        : base($"The attachment disk is nearly full: {freeBytes} of {totalBytes} bytes are free.")
    {
        FreeBytes = freeBytes;
        TotalBytes = totalBytes;
    }

    public long FreeBytes { get; }

    public long TotalBytes { get; }
}
