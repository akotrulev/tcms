namespace Tcms.Execution.Statistics;

/// <summary>One run's verdicts in the fact log.</summary>
internal sealed record PlanTrendRow(string RunKey, DateTime? ExecutedAt, long Passed, long Executed);
