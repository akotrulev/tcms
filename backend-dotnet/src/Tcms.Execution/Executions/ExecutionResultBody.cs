namespace Tcms.Execution.Executions;

/// <summary>
/// A verdict as the caller sent it — the Java <c>ExecutionResultRequest</c>. Every member nullable, so that a missing one is a
/// field error and not a bind failure.
/// </summary>
internal sealed record ExecutionResultBody(
    Guid? StatusId, string? Comment, long? DurationMs, IReadOnlyList<StepResultBody?>? StepResults);
