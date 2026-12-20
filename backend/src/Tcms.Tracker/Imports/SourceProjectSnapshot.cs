namespace Tcms.Tracker.Imports;

/// <summary>Everything one source project holds, as one read pass produced it.</summary>
/// <param name="Issues">Every live issue, in the source's own order.</param>
/// <param name="HistoryEntryCount">The changelog total: counted and never imported.</param>
public sealed record SourceProjectSnapshot(
    IReadOnlyList<SourceIssue> Issues,
    IReadOnlyList<SourceStatus> Statuses,
    IReadOnlyList<SourceType> Types,
    IReadOnlyList<SourceVersion> Versions,
    IReadOnlyList<SourcePerson> People,
    IReadOnlyList<SourceField> Fields,
    int HistoryEntryCount);
