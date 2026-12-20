namespace Tcms.Reporting.Analytics;

/// <summary>One issue's moments and its current band, for the flow's per-week classification.</summary>
internal sealed record FlowIssue(
    DateTimeOffset CreatedAt, DateTimeOffset? StatusEnteredAt, DateTimeOffset? DoneAt, string StatusKind);
