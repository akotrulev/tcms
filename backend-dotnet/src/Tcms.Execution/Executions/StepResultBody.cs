namespace Tcms.Execution.Executions;

/// <summary>One step's verdict inside an <see cref="ExecutionResultBody"/>.</summary>
public sealed record StepResultBody(Guid? StepId, Guid? StatusId, string? Comment);
