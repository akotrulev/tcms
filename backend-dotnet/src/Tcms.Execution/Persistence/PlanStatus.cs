namespace Tcms.Execution.Persistence;

/// <summary><c>test_plan.status</c> as the column spells it — the Java <c>PlanStatus</c>, the contract's <c>TestPlanSummaryStatus</c>.</summary>
internal static class PlanStatus
{
    public const string Draft = "DRAFT";
    public const string InReview = "IN_REVIEW";
    public const string Approved = "APPROVED";
}
