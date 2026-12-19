namespace Tcms.Time;

/// <summary>The hours one issue's entries of one project hold, in approved periods or in the others.</summary>
internal sealed record HoursOnIssue(Guid IssueId, Guid ProjectId, bool Approved, decimal Hours);
