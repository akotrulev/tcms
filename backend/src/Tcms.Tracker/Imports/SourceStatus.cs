namespace Tcms.Tracker.Imports;

/// <summary>One status the source project uses, and how many of its issues are in it.</summary>
public sealed record SourceStatus(string Name, string Category, int Count);
