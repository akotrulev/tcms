namespace Tcms.Tracker.Workflow;

internal sealed record WorkflowStatusBody(Guid? Id, string? Name, string? Kind, bool? Blocking);
