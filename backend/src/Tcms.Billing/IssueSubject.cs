namespace Tcms.Billing;

/// <summary>What an invoice's supporting row says of its issue: the display key and the title, and nothing else.</summary>
internal sealed record IssueSubject(Guid IssueId, string IssueKey, string Title);
