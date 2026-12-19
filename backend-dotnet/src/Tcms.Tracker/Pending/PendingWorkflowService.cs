using Tcms.Http.Contract;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B3 ports the service.</summary>
internal sealed class PendingWorkflowService : IWorkflowService
{
    public Task<ProjectWorkflow?> WorkflowAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B3");

    public Task<TrackerGate<WorkflowOutcome>> ReplaceAsync(
        Guid userId, Guid projectId, WorkflowSubmission submitted, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B3");
}
