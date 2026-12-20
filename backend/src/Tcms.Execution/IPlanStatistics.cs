using Tcms.Http.Contract;

namespace Tcms.Execution;

/// <summary>
/// Where a plan stands, under one aggregation policy — the Java <c>PlanStatisticsService</c>. An interface because the rollup
/// agreement reads it with no HTTP request.
/// </summary>
public interface IPlanStatistics
{
    /// <summary>The plan's statistics as <paramref name="userId"/> reads them; null when the plan is not reachable.</summary>
    Task<PlanStatistics?> StatisticsAsync(
        Guid userId, Guid projectId, Guid planId, AggregationPolicy policy, CancellationToken cancellationToken);
}
