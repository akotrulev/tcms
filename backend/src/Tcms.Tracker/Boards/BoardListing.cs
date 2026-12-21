using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>
/// Plan 037's rule for which issues a board lists. A <c>BUILDING</c> board lists everything but epics; a <c>REFINEMENT</c> board lists
/// the issues whose type needs refinement. Finished work is listed while it is still news: in an open release, or, in no release,
/// for <see cref="DoneWindowDays"/> days after it entered its status. Pure.
/// </summary>
internal static class BoardListing
{
    /// <summary>
    /// The window in whole days, the 14th included (plan 037 OQ7): an issue that entered its status on the day 14 days before
    /// today is listed, one that entered the day before that is not. A day is a calendar day in UTC, so the answer never depends on
    /// the hour a board is read.
    /// </summary>
    public const int DoneWindowDays = 14;

    /// <param name="level">The issue's type level.</param>
    /// <param name="needsRefinement">The issue's type flag.</param>
    /// <param name="statusKind">The kind of the status the issue is in.</param>
    /// <param name="release">The status of the release the issue targets or is in; null for none.</param>
    /// <param name="enteredOn">The day the issue entered its status.</param>
    public static bool Lists(
        BoardKind kind,
        IssueLevel level,
        bool needsRefinement,
        IssueStatusKind statusKind,
        ReleaseStatus? release,
        DateOnly enteredOn,
        DateOnly today)
    {
        if (kind == BoardKind.REFINEMENT ? !needsRefinement : level == IssueLevel.EPIC)
        {
            return false;
        }

        if (statusKind != IssueStatusKind.DONE)
        {
            return true;
        }

        return release is { } held ? held == ReleaseStatus.OPEN : enteredOn >= today.AddDays(-DoneWindowDays);
    }

    /// <summary>The open releases a board offers: every active stack's, but only where a column claims the <c>DONE</c> role.</summary>
    public static IReadOnlyList<BoardOpenRelease> OpenReleases(bool claimsDoneRole, IReadOnlyList<BoardOpenRelease> active) =>
        claimsDoneRole ? active : [];
}
