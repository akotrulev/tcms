namespace Tcms.Reporting;

/// <summary>What a report may say about a case: its display key and its current title.</summary>
public sealed record CaseLabel(string Key, string Title);
