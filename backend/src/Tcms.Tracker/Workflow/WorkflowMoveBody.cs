namespace Tcms.Tracker.Workflow;

internal sealed record WorkflowMoveBody(Guid? FromStatusId, Guid? ToStatusId);
