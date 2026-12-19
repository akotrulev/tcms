namespace Tcms.Tracker.Workflow;

internal sealed record WorkflowTypeBody(Guid? Id, string? Name, string? Level, bool? CountsTowardCompletion);
