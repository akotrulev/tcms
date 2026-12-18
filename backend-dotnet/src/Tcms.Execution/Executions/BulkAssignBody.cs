namespace Tcms.Execution.Executions;

/// <summary>
/// A selection to hand out — the Java <c>ExecutionBulkAssignRequest</c>. <paramref name="Action"/> is a string, so that an
/// unknown one is a field error. An omitted <paramref name="DryRun"/> is a preview.
/// </summary>
internal sealed record BulkAssignBody(string? Action, IReadOnlyList<Guid>? ExecutionIds, bool? DryRun, BulkAssignPayloadBody? Payload)
{
    public bool Previewing => DryRun ?? true;
}
