using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;

namespace Tcms.Tracker.Workflow;

/// <summary>Whether the workflow lets an issue go from one status to another. The review-to-close guard is asked before it.</summary>
internal static class TransitionRules
{
    /// <param name="blockedFrom">Where a blocked issue came from: a legal way out with no row behind it (021 D-c).</param>
    /// <param name="allowedTargets">The workflow's moves from <paramref name="current"/>.</param>
    /// <returns>The refusal, or null when the move is legal.</returns>
    public static TransitionOutcome? Refusal(
        IssueStatusRow current, IssueStatusRow target, Guid? blockedFrom, IReadOnlyCollection<Guid> allowedTargets)
    {
        // Finished work is not waiting for anything, whatever pair the workflow lists.
        if (target.Blocking && IssueCatalogue.KindOf(current) == IssueStatusKind.DONE)
        {
            return new TransitionOutcome.BlockingFromDone(current.Name);
        }

        var unblocking = current.Blocking && target.Id == blockedFrom;
        return unblocking || allowedTargets.Contains(target.Id) ? null : new TransitionOutcome.NotAllowed(current.Name, target.Name);
    }
}
