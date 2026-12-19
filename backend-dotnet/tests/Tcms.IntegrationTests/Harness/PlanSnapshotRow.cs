namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>plan_snapshot</c> row as stored.</summary>
public sealed record PlanSnapshotRow(
    Guid? ExecutionId, string? StatusKind, bool? CountsAsPass, DateTimeOffset? ExecutedAt, string? ReleaseVersion);
