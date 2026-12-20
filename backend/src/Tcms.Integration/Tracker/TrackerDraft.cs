namespace Tcms.Integration.Tracker;

/// <summary>The issue to file.</summary>
internal sealed record TrackerDraft(string Title, string? Body, string? IssueType, string? AreaPath);
