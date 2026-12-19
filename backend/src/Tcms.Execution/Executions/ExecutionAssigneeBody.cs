namespace Tcms.Execution.Executions;

/// <summary>Who one row of the checklist goes to — the Java <c>ExecutionAssigneeRequest</c>. Null takes it back.</summary>
internal sealed record ExecutionAssigneeBody(Guid? AssigneeId);
