namespace Tcms.Storage;

/// <summary>The volume the attachment root is on, read afresh at every call. A port, so a test names the numbers.</summary>
public interface IDiskSpace
{
    /// <summary>What this process may still write: space reserved for the superuser is not in it.</summary>
    long FreeBytes { get; }

    long TotalBytes { get; }
}
