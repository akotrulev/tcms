namespace Tcms.Tracker.Releases.Runbooks;

/// <summary><c>CarriedCheckInput</c> as bound in a request.</summary>
internal sealed record CarriedCheckBody(string? IssueKey, string? CheckId, string? CheckText);
