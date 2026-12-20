using Tcms.Tracker.Issues;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;

namespace Tcms.Tracker.Workflow;

/// <summary>Whether the workflow lets an issue go from one status to another. The review-to-close guard is asked before it.</summary>
internal static class TransitionRules
{
    /// <param name="allowedTargets">The workflow's moves from <paramref name="current"/>.</param>
    /// <returns>The refusal, or null when the move is legal.</returns>
    public static TransitionOutcome? Refusal(IssueStatusRow current, IssueStatusRow target, IReadOnlyCollection<Guid> allowedTargets) =>
        allowedTargets.Contains(target.Id) ? null : new TransitionOutcome.NotAllowed(current.Name, target.Name);
}
