using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// Runs the outbox the host's fake clock never fires (plan 038 D3). <see cref="CompanyAsync"/> is the dispatcher's pass over one company and is what a test
/// does after each delivery; <see cref="EveryCompanyAsync"/> is <see cref="OutboxDispatcherService.RunOnceAsync"/>, the pass over every company the isolation
/// rows need (test plan OQ18). Its cost grows with the companies the database holds, so a fixture that takes it is
/// <see cref="OwnDatabaseAttribute"/>.
/// </summary>
public static class OutboxDrain
{
    private const int MostPasses = 5;

    /// <summary>Passes over <paramref name="companyId"/> until one delivers nothing; the number delivered in all.</summary>
    public static async Task<int> CompanyAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var total = 0;
        var delivered = 0;
        var passes = 0;
        do
        {
            await using var scope = SuiteSetup.Current.App.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
            delivered = await OutboxBinding.DispatchDueAsync(scope.ServiceProvider, cancellationToken);
            total += delivered;
            passes++;
        }
        while (delivered > 0 && passes < MostPasses);

        return total;
    }

    /// <summary>The pass over every company, through the hosted service itself.</summary>
    public static Task<OutboxRun> EveryCompanyAsync(CancellationToken cancellationToken) =>
        SuiteSetup.Current.App.Services.GetServices<IHostedService>().OfType<OutboxDispatcherService>().Single().RunOnceAsync(cancellationToken);
}
