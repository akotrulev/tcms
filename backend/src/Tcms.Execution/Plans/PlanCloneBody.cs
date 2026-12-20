namespace Tcms.Execution.Plans;

/// <summary>The Java <c>PlanCloneRequest</c>: the new plan's name. Everything else is the source's.</summary>
internal sealed record PlanCloneBody(string? Name);
