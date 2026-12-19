namespace Tcms.Storage;

/// <summary>One root's directory, under <c>Storage:Evidence</c>, <c>Storage:Reports</c> or <c>Storage:RawReports</c>.</summary>
public sealed class StorageRootOptions
{
    /// <summary>The directory the root's keys resolve under. Relative paths resolve against the working directory.</summary>
    public string Root { get; set; } = string.Empty;
}
