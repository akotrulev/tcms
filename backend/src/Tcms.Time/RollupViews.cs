using Tcms.Http.Contract;
using Tcms.Time.Persistence;

namespace Tcms.Time;

/// <summary>The rollup rows as <c>/time/rollup/*</c> serves them. Pending is never summed into approved (016 D-d).</summary>
internal static class RollupViews
{
    public static TimeRollup Of(IssueSubject issue, IssueTimeRollup? stored) =>
        new(
            (double)(stored?.ApprovedHours ?? 0m),
            (double?)issue.EstimateHours,
            issue.IssueKey,
            (double)(stored?.PendingHours ?? 0m));

    /// <summary>
    /// The epic panel: totals over the epic and its counted children together, since hours logged against the epic itself were
    /// worked, and one row per child.
    /// </summary>
    public static EpicTimeRollup Epic(
        IssueSubject epic, IReadOnlyList<EpicChildFact> children, IReadOnlyDictionary<Guid, IssueTimeRollup> stored)
    {
        var own = stored.GetValueOrDefault(epic.IssueId);
        var estimate = epic.EstimateHours ?? 0m;
        var approved = own?.ApprovedHours ?? 0m;
        var pending = own?.PendingHours ?? 0m;
        var rows = new List<Children>(children.Count);
        foreach (var child in children)
        {
            var row = stored.GetValueOrDefault(child.IssueId);
            var childApproved = row?.ApprovedHours ?? 0m;
            estimate += child.EstimateHours ?? 0m;
            approved += childApproved;
            pending += row?.PendingHours ?? 0m;

            // An unestimated child cannot be over its estimate, which the lifted comparison answers.
            rows.Add(new Children(
                (double)childApproved, (double?)child.EstimateHours, child.IssueKey, childApproved > child.EstimateHours,
                child.Title));
        }

        return new EpicTimeRollup((double)approved, rows, epic.IssueKey, (double)estimate, (double)pending);
    }
}
