namespace Tcms.Tracker.Imports;

/// <summary>One issue type the source project uses, and how many issues hold it.</summary>
public sealed record SourceType(string Name, bool Subtask, int Count);
