namespace Tcms.Reporting.Analytics;

/// <summary>One counted issue in a release, reduced to the two moments the burn-up needs.</summary>
internal sealed record ReleaseIssue(DateTimeOffset? AssignedAt, DateTimeOffset? DoneAt);
