using Tcms.Http.Contract;

namespace Tcms.Tracker.Workflow;

/// <summary>
/// The document a settings screen submits. Its own record, not <c>ProjectWorkflow</c>: a new status or type has no <c>id</c>, and
/// a member left out must be told from one sent as zero.
/// </summary>
internal sealed record WorkflowBody(
    IReadOnlyList<WorkflowStatusBody?>? Statuses,
    IReadOnlyList<WorkflowTypeBody?>? Types,
    IReadOnlyList<WorkflowMoveBody?>? Transitions)
{
    /// <summary>The document as the service takes it, or null with why it cannot be read.</summary>
    public (WorkflowSubmission? Document, IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) Read()
    {
        var errors = new FieldErrors();
        var statuses = new List<SubmittedStatus>();
        foreach (var status in (Statuses ?? []).OfType<WorkflowStatusBody>())
        {
            if (Named<IssueStatusKind>(status.Kind) is { } kind)
            {
                statuses.Add(new SubmittedStatus(status.Id, status.Name ?? string.Empty, kind, statuses.Count, status.Blocking == true));
            }
            else
            {
                errors.Add("statuses", "Every status needs a kind: NOT_STARTED, IN_PROGRESS or DONE.");
            }
        }

        var types = new List<IssueTypeRef>();
        foreach (var type in (Types ?? []).OfType<WorkflowTypeBody>().Where(type => !string.IsNullOrWhiteSpace(type.Name)))
        {
            if (Named<IssueLevel>(type.Level) is { } level)
            {
                types.Add(new IssueTypeRef(type.CountsTowardCompletion == true, type.Id ?? Guid.Empty, level, type.Name!));
            }
            else
            {
                errors.Add("types", "Every type needs a level: EPIC, STORY or TASK.");
            }
        }

        var moves = (Transitions ?? []).OfType<WorkflowMoveBody>()
            .Where(move => move is { FromStatusId: not null, ToStatusId: not null })
            .Select(move => new Transitions(move.FromStatusId!.Value, move.ToStatusId!.Value))
            .ToList();
        return errors.IsEmpty
            ? (new WorkflowSubmission(statuses, types, moves), errors.ToDictionary())
            : (null, errors.ToDictionary());
    }

    private static T? Named<T>(string? wire)
        where T : struct, Enum =>
        Enum.GetNames<T>().Contains(wire, StringComparer.Ordinal) ? Enum.Parse<T>(wire!) : null;
}
