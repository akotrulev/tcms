using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Issues;

/// <summary>
/// The work table's sort, over rows already read because two of its keys are on rows the query does not join. Newest number
/// first by default; keys order by <c>key_seq</c> and never by the string, which would put <c>ACME-100</c> before <c>ACME-2</c>.
/// </summary>
internal static class IssueSort
{
    public static IReadOnlyList<IssueRow> Apply(IEnumerable<IssueRow> issues, string? sort, Func<Guid, int> statusPosition)
    {
        var ordered = sort switch
        {
            "title" => issues.OrderBy(issue => issue.Title, StringComparer.OrdinalIgnoreCase),
            "status" => issues.OrderBy(issue => statusPosition(issue.StatusId)),
            "dueDate" => issues.OrderBy(issue => issue.DueDate is null).ThenBy(issue => issue.DueDate),
            "estimateHours" => issues.OrderBy(issue => issue.EstimateHours is null).ThenBy(issue => issue.EstimateHours),
            "key" => issues.OrderBy(issue => issue.KeySeq),
            _ => issues.OrderByDescending(issue => issue.KeySeq),
        };
        return ordered.ThenBy(issue => issue.KeySeq).ToList();
    }
}
