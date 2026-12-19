namespace Tcms.Time;

/// <summary>One counted child of an epic.</summary>
internal sealed record EpicChildFact(Guid IssueId, string IssueKey, string Title, decimal? EstimateHours);
