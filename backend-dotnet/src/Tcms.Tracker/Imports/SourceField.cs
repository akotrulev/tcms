namespace Tcms.Tracker.Imports;

/// <summary>One field the source project holds values for, and how many issues hold one.</summary>
public sealed record SourceField(string Name, string Type, bool Custom, int ValueCount);
