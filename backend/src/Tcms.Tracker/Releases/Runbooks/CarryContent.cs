namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>A carried condition as sent, trimmed, its issue still named by key.</summary>
internal sealed record CarryContent(string IssueKey, string? CheckId, string? CheckText);
