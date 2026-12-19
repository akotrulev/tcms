namespace Tcms.Tracker.Imports;

/// <summary>A fix version in the source, which becomes a release.</summary>
public sealed record SourceVersion(string Name, bool Released);
