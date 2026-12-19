namespace Tcms.Reporting;

/// <summary>What a report may say about a case: its display key and its current title.</summary>
public sealed record CaseLabel(string Key, string Title)
{
    /// <summary>The case as a report's table cell names it.</summary>
    public string Display => $"{Key} — {Title}";
}
