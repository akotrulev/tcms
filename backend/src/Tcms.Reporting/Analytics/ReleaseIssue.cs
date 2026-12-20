namespace Tcms.Reporting.Analytics;

/// <summary>
/// One counted issue in a release, reduced to the two moments the burn-up needs: when it was assigned to the release, and when it
/// was moved in. An issue only targeting the release has no <c>IncludedAt</c>.
/// </summary>
internal sealed record ReleaseIssue(DateTimeOffset? AssignedAt, DateTimeOffset? IncludedAt);
