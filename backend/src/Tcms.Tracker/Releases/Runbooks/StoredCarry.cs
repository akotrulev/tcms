namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>One carried condition as <c>runbook_revision.carries</c> holds it: the issue by id, so a read names its key as it is.</summary>
/// <param name="CheckId">Null for the issue as a whole.</param>
internal sealed record StoredCarry(Guid IssueId, string? CheckId, string? CheckText);
