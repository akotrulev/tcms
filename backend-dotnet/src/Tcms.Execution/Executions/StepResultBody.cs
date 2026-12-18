namespace Tcms.Execution.Executions;

/// <summary>One step's verdict inside an <see cref="ExecutionResultBody"/>.</summary>
internal sealed record StepResultBody(Guid? StepId, Guid? StatusId, string? Comment);
