using Tcms.Tenancy;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Sorting;

/// <summary>The one way an issue starts waiting to be sorted (plan 040). The caller saves it in its own unit of work.</summary>
internal static class SortRequest
{
    /// <summary>Runs that may take an issue for one request before it stops waiting.</summary>
    public const int MaxAttempts = 3;

    /// <summary>False, and nothing written or recorded, for an issue in a cut or closed release.</summary>
    /// <param name="release">The release the issue is in or targets, or null for none.</param>
    public static bool Mark(IssueRow issue, ReleaseSlot? release, DateTimeOffset now, IOutbox outbox)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (!Wait(issue, release, now))
        {
            return false;
        }

        Announce(outbox, issue.ProjectId);
        return true;
    }

    /// <summary><see cref="Mark"/> over many issues, with one event for each project that has one marked.</summary>
    /// <returns>How many of the marked were not already waiting.</returns>
    public static int MarkAll(
        IReadOnlyList<(IssueRow Issue, ReleaseSlot? Release)> issues, DateTimeOffset now, IOutbox outbox)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var projects = new HashSet<Guid>();
        var started = 0;
        foreach (var (issue, release) in issues)
        {
            var waiting = IsWaiting(issue);
            if (Wait(issue, release, now))
            {
                projects.Add(issue.ProjectId);
                started += waiting ? 0 : 1;
            }
        }

        foreach (var projectId in projects)
        {
            Announce(outbox, projectId);
        }

        return started;
    }

    /// <summary>Records that the project has issues waiting, in the caller's unit of work.</summary>
    public static void Announce(IOutbox outbox, Guid projectId)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Record(SortingSignal.Aggregate, projectId, OutboxEvents.IssueSortRequested, new SortingSignal(projectId));
    }

    public static bool IsWaiting(IssueRow issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.SortRequestedAt is not null && issue.SortAttempts < MaxAttempts;
    }

    private static bool Wait(IssueRow issue, ReleaseSlot? release, DateTimeOffset now)
    {
        if (IssueReleaseRules.IsFrozen(release))
        {
            return false;
        }

        issue.WaitForSorting(now);
        return true;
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
