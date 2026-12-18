namespace Tcms.Execution.Plans;

/// <summary>The Java <c>PlanStatusRequest</c>: an absolute target, a string so that an unknown one is a field error.</summary>
internal sealed record PlanStatusBody(string? Status);
