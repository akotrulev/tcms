using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Releases;

/// <summary>
/// Plan 037's release effect: what a status change does to an issue's stack, target release and "in the release". Pure. Entering the
/// <c>DONE</c> role puts the work in its stack's open release; leaving it takes it out while that release is open. A status of kind
/// <c>DONE</c> that holds no role ships nothing, and a cut or closed release is never touched.
/// </summary>
internal static class ReleaseMembership
{
    /// <summary>True when the move enters the <c>DONE</c> role from another status.</summary>
    public static bool Enters(IssueStatusRole? from, IssueStatusRole? to) => to == IssueStatusRole.DONE && from != IssueStatusRole.DONE;

    /// <summary>True when the move leaves the <c>DONE</c> role for another status.</summary>
    public static bool Leaves(IssueStatusRole? from, IssueStatusRole? to) => from == IssueStatusRole.DONE && to != IssueStatusRole.DONE;

    /// <summary>
    /// The stack whose facts <see cref="Effect"/> needs, which the caller reads (and share-locks) first: the issue's own, else the
    /// project's only active stack. Null for an epic, which has no stack, and for none or several active stacks.
    /// </summary>
    public static Guid? StackToRead(bool isEpic, IssuePlacement current, IReadOnlyCollection<Guid> activeStackIds)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(activeStackIds);
        if (isEpic)
        {
            return null;
        }

        if (current.StackId is { } own)
        {
            return own;
        }

        return activeStackIds.Count == 1 ? activeStackIds.Single() : null;
    }

    /// <summary>
    /// The locking read of a stack's open release, made once more when it finds none: a row a cut has just moved out of <c>OPEN</c>
    /// drops out of the statement that waited for it, and only the next statement sees the release the cut opened.
    /// </summary>
    public static async Task<IReadOnlyList<Guid>> LockedOpenReleaseAsync(Func<Task<List<Guid>>> lockingRead)
    {
        ArgumentNullException.ThrowIfNull(lockingRead);
        var found = await lockingRead();
        return found.Count > 0 ? found : await lockingRead();
    }

    /// <summary>Where the issue sits after moving from the status in role <paramref name="from"/> to the one in <paramref name="to"/>.</summary>
    /// <param name="currentRelease">The release the issue targets now, or null.</param>
    /// <param name="stack">Facts of <see cref="StackToRead"/>, or null when it named none.</param>
    public static IssuePlacement Effect(
        IssueStatusRole? from, IssueStatusRole? to, IssuePlacement current, ReleaseSlot? currentRelease, StackFacts? stack)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (Leaves(from, to))
        {
            return currentRelease is { Status: ReleaseStatus.OPEN } && current.Included ? current with { Included = false } : current;
        }

        if (!Enters(from, to) || stack is null || stack.Archived || currentRelease is { Status: ReleaseStatus.CUT or ReleaseStatus.CLOSED })
        {
            return current;
        }

        if (current.StackId is not null && current.ReleaseId is not null)
        {
            return current with { Included = true };
        }

        return stack.OpenRelease is { Status: ReleaseStatus.OPEN } open
            ? new IssuePlacement(stack.Id, open.Id, true)
            : current;
    }
}
