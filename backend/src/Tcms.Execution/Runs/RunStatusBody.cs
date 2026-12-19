namespace Tcms.Execution.Runs;

/// <summary>The Java <c>RunStatusRequest</c>: an absolute target, a string so that an unknown one is a field error.</summary>
public sealed record RunStatusBody(string? Status);
