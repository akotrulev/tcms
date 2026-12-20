using Microsoft.Extensions.DependencyInjection;
using Tcms.Execution;
using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Reads through <see cref="IPlanStatistics"/> and <see cref="ISuiteHistory"/>, and one tick of the refresh (plan 028 Q4).</summary>
public sealed class RollupFlow(TcmsAppFactory host, RollupWorld world, CancellationToken cancellationToken)
{
    public Task<PlanStatistics> PlanAsync(AggregationPolicy policy) =>
        new HostUnitOfWork(host).RunAsync(
            world.Company,
            async services => await services.GetRequiredService<IPlanStatistics>()
                    .StatisticsAsync(world.User, world.Project, world.Plan, policy, cancellationToken)
                ?? throw new InvalidOperationException("The fixture's plan is not reachable."),
            cancellationToken);

    public Task<SuiteHistoryResponse> SuiteAsync(Guid suiteId) =>
        new HostUnitOfWork(host).RunAsync(
            world.Company,
            async services => await services.GetRequiredService<ISuiteHistory>()
                    .HistoryAsync(world.User, world.Project, suiteId, cancellationToken)
                ?? throw new InvalidOperationException("The fixture's suite is not reachable."),
            cancellationToken);

    /// <summary>One scheduler tick, in the scheduler's order: the fact log first, then the rollups.</summary>
    public async Task RefreshAsync()
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(world.Company);
        await ReportingRollupBinding.RefreshFactsAsync(scope.ServiceProvider, cancellationToken);
        await ReportingRollupBinding.RefreshRollupsAsync(scope.ServiceProvider, cancellationToken);
    }
}
