namespace Tcms.Execution.Statistics;

/// <summary>One recorded case of one plan, collapsed by the database.</summary>
internal sealed record LatestResult(Guid PlanId, Guid CaseId, string LatestKind, bool Covered);
