using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Issues;

/// <summary>
/// What sorting reads of an issue: a change to any of it sorts the issue again (plan 040 AC2). Criteria are compared by their
/// text, because every write gives them new ids and ticking one changes nothing sorting reads.
/// </summary>
internal sealed record SortedText(string Title, string? Description, string Criteria, Guid? ParentId)
{
    public static SortedText Of(IssueRow issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return new SortedText(
            issue.Title,
            issue.Description,
            string.Join('\n', CriteriaColumn.Parse(issue.AcceptanceCriteria).Select(criterion => criterion.Text)),
            issue.ParentId);
    }
}
