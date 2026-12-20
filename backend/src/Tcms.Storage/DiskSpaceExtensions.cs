namespace Tcms.Storage;

/// <summary>The disk floor and the low-space warning, as shares of the whole volume. A share that is met exactly is met.</summary>
public static class DiskSpaceExtensions
{
    /// <summary>Whether <paramref name="incomingBytes"/> more would still leave <paramref name="minFreePercent"/> of the disk free.</summary>
    public static bool Admits(this IDiskSpace disk, long incomingBytes, int minFreePercent)
    {
        ArgumentNullException.ThrowIfNull(disk);
        return Holds(disk.FreeBytes - incomingBytes, disk.TotalBytes, minFreePercent);
    }

    /// <summary>Whether less than <paramref name="percent"/> of the disk is free.</summary>
    public static bool IsBelow(this IDiskSpace disk, int percent)
    {
        ArgumentNullException.ThrowIfNull(disk);
        return !Holds(disk.FreeBytes, disk.TotalBytes, percent);
    }

    private static bool Holds(long free, long total, int percent) => (Int128)free * 100 >= (Int128)total * percent;
}
