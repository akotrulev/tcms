using Tcms.Http.Contract;

namespace Tcms.Tracker;

/// <summary>The Java <c>WorkflowService</c>: a project's statuses, types and legal moves, read and replaced whole.</summary>
public interface IWorkflowService
{
    /// <summary>The workflow as <paramref name="userId"/> reads it; null when the project is not reachable.</summary>
    Task<ProjectWorkflow?> WorkflowAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);

    Task<TrackerGate<WorkflowOutcome>> ReplaceAsync(
        Guid userId, Guid projectId, WorkflowSubmission submitted, CancellationToken cancellationToken);

    /// <summary>Removes one status and moves the issues holding it to <paramref name="reassignToStatusId"/>, in one transaction.</summary>
    Task<TrackerGate<WorkflowOutcome>> RemoveStatusAsync(
        Guid userId, Guid projectId, Guid statusId, Guid? reassignToStatusId, CancellationToken cancellationToken);
}

/// <summary>
/// The workflow document as a settings screen submits it, the Java <c>WorkflowView</c> on its way in. A status with no
/// <c>Id</c> is new, which the contract's <c>IssueStatusRef</c> cannot say.
/// </summary>
public sealed record WorkflowSubmission(
    IReadOnlyList<SubmittedStatus> Statuses, IReadOnlyList<IssueTypeRef> Types, IReadOnlyList<Transitions> Transitions);

public sealed record SubmittedStatus(Guid? Id, string Name, IssueStatusKind Kind, int Position, IssueStatusRole? Role);

/// <summary>The Java <c>WorkflowService.Outcome</c>.</summary>
public abstract record WorkflowOutcome
{
    private WorkflowOutcome()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : WorkflowOutcome;

    public sealed record StatusInUse(string Name, long Count) : WorkflowOutcome;

    public sealed record LastDoneStatus : WorkflowOutcome;

    /// <summary>A status holding a role cannot be removed (plan 037); it is renamed.</summary>
    public sealed record StatusHasRole(string Name, IssueStatusRole Role) : WorkflowOutcome;

    public sealed record Replaced(ProjectWorkflow View) : WorkflowOutcome;

    public sealed record Removed : WorkflowOutcome;
}
