namespace Tcms.Tracker.Sorting;

/// <summary>
/// This module's reading of the two sorting events (plan 040): <c>tracker.issue_sort_requested</c>, which it raises, and
/// <c>assist.issues_sorted</c>, which it handles. The member name is a wire format.
/// </summary>
internal sealed record SortingSignal(Guid ProjectId)
{
    public const string Aggregate = "project";
}
