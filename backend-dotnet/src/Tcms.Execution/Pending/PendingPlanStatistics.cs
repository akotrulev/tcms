using Tcms.Http.Contract;

namespace Tcms.Execution.Pending;

/// <summary>Plan 028 Q4's stand-in until plan 028 B7 ports <c>PlanStatisticsService</c>.</summary>
internal sealed class PendingPlanStatistics : IPlanStatistics
{
    public Task<PlanStatistics?> StatisticsAsync(
        Guid userId, Guid projectId, Guid planId, AggregationPolicy policy, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B7");
}
