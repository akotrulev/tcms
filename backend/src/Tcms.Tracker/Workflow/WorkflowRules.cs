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

        return null;
    }

    /// <summary>
    /// The first refusal of a document over what is stored. A role is asked about before the document's own shape, so leaving out
    /// the status that holds <c>DONE</c> is "that status has a role", not "keep one status that means done"; a document with no
    /// status at all is still the plainer answer.
    /// </summary>
    public static WorkflowOutcome? Refusal(WorkflowSubmission submitted, IReadOnlyList<StatusRoleFact> stored) =>
        (submitted.Statuses.Count > 0 ? RoleRefusal(stored, submitted.Statuses) : null) ?? Refusal(submitted);

    /// <summary>
    /// What the roles of the stored statuses refuse. A role is the automation's way to find a status, so it is not edited: a
    /// submitted status carries the role the stored one holds (<c>400</c>), and a status holding one is renamed, never left out
    /// (<c>422</c>).
    /// </summary>
    public static WorkflowOutcome? RoleRefusal(IReadOnlyList<StatusRoleFact> stored, IReadOnlyList<SubmittedStatus> submitted)
    {
        var byId = stored.ToDictionary(status => status.Id);
        var errors = new FieldErrors();
        foreach (var status in submitted)
        {
            var held = status.Id is { } id && byId.TryGetValue(id, out var existing) ? existing.Role : null;
            if (status.Role != held)
            {
                errors.Add(Statuses, $"{status.Name.Trim()} has its role from the product: a role is not changed or removed here.");
            }
        }

        if (!errors.IsEmpty)
        {
            return new WorkflowOutcome.Invalid(errors.ToDictionary());
        }

        var kept = submitted.Select(status => status.Id).OfType<Guid>().ToHashSet();
        var lost = stored.FirstOrDefault(status => !kept.Contains(status.Id) && status.Role is not null);
        return lost is null ? null : new WorkflowOutcome.StatusHasRole(lost.Name, lost.Role!.Value);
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
