namespace Tcms.Execution.Plans;

/// <summary>The Java <c>PlanArchiveRequest</c>. Absent is a refusal, never a default.</summary>
internal sealed record PlanArchiveBody(bool? Archived);
