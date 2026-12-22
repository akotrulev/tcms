using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Issues;

/// <summary>The values sorting fills and their confirmed marks, as one issue holds them at a moment.</summary>
internal sealed record SortingState(
    Guid? AreaId,
    bool AreaConfirmed,
    Guid? AudienceId,
    bool AudienceConfirmed,
    Guid? StackId,
    bool StackConfirmed,
    string? Summary,
    bool SummaryConfirmed)
{
    public static SortingState Of(IssueRow issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return new SortingState(
            issue.AreaId, issue.AreaConfirmed, issue.AudienceId, issue.AudienceConfirmed,
            issue.StackId, issue.StackConfirmed, issue.Summary, issue.SummaryConfirmed);
    }
}
