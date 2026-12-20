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

    /// <summary>The names of the statuses in <paramref name="allowedTargets"/>, in workflow order, for a refusal to say where the issue can go.</summary>
    public static IReadOnlyList<string> LegalNames(IssueCatalogue catalogue, IEnumerable<Guid> allowedTargets)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(allowedTargets);
        return allowedTargets
            .Select(id => catalogue.Statuses.GetValueOrDefault(id))
            .OfType<IssueStatusRow>()
            .OrderBy(status => status.Position).ThenBy(status => status.Id)
            .Select(status => status.Name)
            .ToList();
    }
}
