namespace Tcms.Tracker.Attachments;

/// <summary>What removing one file of an issue did.</summary>
internal enum FileRemoval
{
    Removed,

    /// <summary>The caller may see the file and may not remove it.</summary>
    Forbidden,

    /// <summary>Evidence of a release that has been closed: nobody removes it.</summary>
    Frozen,

    /// <summary>No such issue the caller can see, or no such file on it.</summary>
    NotFound,
}
