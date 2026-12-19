using Tcms.Http;
using Tcms.Http.Contract;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Issues;

/// <summary>A PATCH over the stored row: a field sent as <c>null</c> clears, one not sent stays.</summary>
internal static class IssuePatch
{
    /// <summary>The stored values with the sent fields overlaid, not yet validated.</summary>
    public static IssueEdit Merge(IssueRow issue, IssueUpdateBody request, PatchBody patch, IIdGenerator ids)
    {
        ArgumentNullException.ThrowIfNull(issue);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(patch);
        return new IssueEdit(
            patch.Has("title") ? request.Title ?? string.Empty : issue.Title,
            patch.Has("description") ? request.Description : issue.Description,
            patch.Has("acceptanceCriteria")
                ? CriteriaColumn.Numbered((request.AcceptanceCriteria ?? []).Select(row => (row?.Text, row?.Done ?? false)), ids)
                : CriteriaColumn.Parse(issue.AcceptanceCriteria),
            patch.Has("priority") ? request.Priority ?? Priority.MEDIUM : Enum.Parse<Priority>(issue.Priority),
            patch.Has("estimateHours") ? request.EstimateHours : (double?)issue.EstimateHours,
            patch.Has("startDate") ? request.StartDate : issue.StartDate,
            patch.Has("targetDate") ? request.TargetDate : issue.TargetDate,
            patch.Has("dueDate") ? request.DueDate : issue.DueDate,
            patch.Has("assigneeId") ? request.AssigneeId : issue.AssigneeId,
            patch.Has("releaseId") ? request.ReleaseId : issue.ReleaseId);
    }

    /// <summary>The pull request link after this PATCH: stripped, and cleared by a blank one.</summary>
    public static string? PrUrl(IssueRow issue, IssueUpdateBody request, PatchBody patch)
    {
        ArgumentNullException.ThrowIfNull(issue);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(patch);
        if (!patch.Has("prUrl"))
        {
            return issue.PrUrl;
        }

        return string.IsNullOrWhiteSpace(request.PrUrl) ? null : request.PrUrl.Trim();
    }
}
