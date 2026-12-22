using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Sorting;

/// <summary>The one way an issue starts waiting to be sorted (plan 040). The caller saves it in its own unit of work.</summary>
internal static class SortRequest
{
    /// <summary>Runs that may take an issue for one request before it stops waiting.</summary>
    public const int MaxAttempts = 3;

    /// <summary>False, and nothing written, for an issue in a cut or closed release.</summary>
    /// <param name="release">The release the issue is in or targets, or null for none.</param>
    public static bool Mark(IssueRow issue, ReleaseSlot? release, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (IssueReleaseRules.IsFrozen(release))
        {
            return false;
        }

        issue.WaitForSorting(now);
        return true;
    }

    public static bool IsWaiting(IssueRow issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.SortRequestedAt is not null && issue.SortAttempts < MaxAttempts;
    }

    /// <summary>Called after the marks have committed.</summary>
    public static void Count(int issues)
    {
        if (issues > 0)
        {
            TrackerTelemetry.SortingRequests.Add(issues);
        }
    }
}
