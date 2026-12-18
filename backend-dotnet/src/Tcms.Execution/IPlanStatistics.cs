using Tcms.Http.Contract;

namespace Tcms.Execution;

/// <summary>
/// Where a plan stands, under one aggregation policy — the Java <c>PlanStatisticsService</c>. Declared in plan 028 Q4 so the
/// rollup agreement could be written before the code; plan 028 B7 implements it.
/// </summary>
public interface IPlanStatistics
{
    /// <summary>The plan's statistics as <paramref name="userId"/> reads them; null when the plan is not reachable.</summary>
    Task<PlanStatistics?> StatisticsAsync(
        Guid userId, Guid projectId, Guid planId, AggregationPolicy policy, CancellationToken cancellationToken);
}
