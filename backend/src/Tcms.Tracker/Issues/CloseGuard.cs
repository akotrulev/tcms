using Tcms.Project;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Issues;

/// <summary>
/// The review-to-close guard (D33), asked once so the issue view, the board cards and a transition cannot disagree. An
/// unassigned issue is not guarded: nobody is the author of work nobody has taken.
/// </summary>
internal static class CloseGuard
{
    /// <summary>Whether <c>DONE</c>-kind targets are withheld from <paramref name="userId"/> on <paramref name="issue"/>.</summary>
    public static bool Binds(ReviewSettings policy, IssueRow issue, Guid userId)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(issue);
        return policy.ReviewEnabledIssue && !policy.AuthorMayApproveOwnWork && issue.AssigneeId == userId;
    }
}
