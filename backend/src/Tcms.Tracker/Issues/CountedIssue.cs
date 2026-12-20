using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>One issue under an epic, flattened to the three facts its derived figures need (the Java <c>CountedIssue</c>).</summary>
/// <param name="CountsTowardCompletion">False for a spike and for every epic-level type.</param>
/// <param name="Kind">The status's kind, never its name.</param>
/// <param name="EstimateHours">Null is "not estimated", which turns a whole epic's basis from hours to count.</param>
internal sealed record CountedIssue(bool CountsTowardCompletion, IssueStatusKind Kind, double? EstimateHours)
{
    public bool IsDone => Kind == IssueStatusKind.DONE;
}
