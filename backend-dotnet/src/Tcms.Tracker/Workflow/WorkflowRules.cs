using Tcms.Http.Contract;

namespace Tcms.Tracker.Workflow;

/// <summary>What a submitted workflow document is refused for, and which of its moves are stored.</summary>
internal static class WorkflowRules
{
    private const string Statuses = "statuses";

    /// <summary>The first refusal that needs no stored state, or null.</summary>
    public static WorkflowOutcome? Refusal(WorkflowSubmission submitted)
    {
        if (submitted.Statuses.Count == 0)
        {
            return new WorkflowOutcome.Invalid(FieldErrors.One(Statuses, "A project needs at least one status."));
        }

        if (submitted.Statuses.All(status => status.Kind != IssueStatusKind.DONE))
        {
            return new WorkflowOutcome.LastDoneStatus();
        }

        var errors = new FieldErrors();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var status in submitted.Statuses)
        {
            var name = status.Name.Trim();
            if (name.Length == 0)
            {
                errors.Add(Statuses, "Every status needs a name.");
            }
            else if (!names.Add(name.ToLowerInvariant()))
            {
                errors.Add(Statuses, $"Two statuses are both called {name}.");
            }
        }

        if (!errors.IsEmpty)
        {
            return new WorkflowOutcome.Invalid(errors.ToDictionary());
        }

        var blocking = submitted.Statuses.Where(status => status.Blocking).Select(status => status.Name.Trim()).ToList();
        return blocking.Count > 1 ? new WorkflowOutcome.TwoBlockingStatuses(blocking) : null;
    }

    /// <summary>
    /// The submitted moves between two different statuses of the document, each once. The rest are dropped, not refused: a screen
    /// that submits a matrix sends cells for a row it has just deleted.
    /// </summary>
    public static IReadOnlyList<Transitions> Moves(IReadOnlyList<Transitions> submitted, IReadOnlySet<Guid> statusIds) =>
        submitted
            .Where(move => move.FromStatusId != move.ToStatusId
                && statusIds.Contains(move.FromStatusId) && statusIds.Contains(move.ToStatusId))
            .DistinctBy(move => (move.FromStatusId, move.ToStatusId))
            .ToList();
}
