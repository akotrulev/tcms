namespace Tcms.Storage;

public static class StorageRootExtensions
{
    /// <summary>
    /// The root's stable name — <c>evidence</c>, <c>reports</c>, <c>raw-reports</c> — the word an export archive
    /// prefixes its files with. Not the member name: archives outlive the enum.
    /// </summary>
    public static string Label(this StorageRoot root) => root switch
    {
        StorageRoot.Evidence => "evidence",
        StorageRoot.Reports => "reports",
        StorageRoot.RawReports => "raw-reports",
        _ => throw new ArgumentOutOfRangeException(nameof(root), root, "Not a storage root."),
    };
}
