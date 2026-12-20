namespace Tcms.Execution.Executions;

/// <summary><c>assigneeId</c> for an assignment, <c>assigneeIds</c> for a distribution — never both.</summary>
internal sealed record BulkAssignPayloadBody(Guid? AssigneeId, IReadOnlyList<Guid>? AssigneeIds);
