namespace Tcms.Tracker.Imports;

/// <summary>One field's identity as the source's field list reports it, under the id an issue document carries.</summary>
internal sealed record SourceFieldMeta(string Name, string Type, bool Custom);
