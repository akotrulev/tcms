using Microsoft.Extensions.DependencyInjection;
using Tcms.Execution;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The plan page's own figures, read from <see cref="IPlanStatistics"/> as the lead, with no request behind the call.</summary>
public sealed class PlanStandingFlow(TcmsAppFactory host, AggregateCrossCheckWorld world, CancellationToken cancellationToken)
{
    public async Task<PlanStatistics> StatisticsAsync(AggregationPolicy policy) =>
        await new HostUnitOfWork(host).RunAsync(
            world.Acme.Company,
            services => services.GetRequiredService<IPlanStatistics>()
                .StatisticsAsync(world.Lead, world.Acme.Project, world.Plan, policy, cancellationToken),
            cancellationToken)
        ?? throw new AssertionException("The lead cannot reach the plan");
}
