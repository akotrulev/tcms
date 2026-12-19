namespace Tcms.Execution.Statistics;

/// <summary>
/// One case's current verdict in one configuration, as <c>plan_snapshot</c> holds it. The kind is the one resolved when the
/// rollup was written, so renaming a status between two ticks does not change what a past verdict meant.
/// </summary>
internal sealed record PlanSnapshotRow(
    Guid ExecutionId,
    Guid CaseId,
    Guid ConfigurationId,
    string StatusKind,
    DateTime? ExecutedAt,
    DateTime UpdatedAt);
