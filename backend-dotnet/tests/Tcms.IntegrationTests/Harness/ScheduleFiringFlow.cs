using Microsoft.Extensions.DependencyInjection;
using Tcms.Execution;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Drives <see cref="IRunScheduleFiring"/> as the poller does (plan 028 Q5): each call is one DI scope of the host, the company set
/// and no transaction opened, because the unit of work is the service's own.
/// </summary>
public sealed class ScheduleFiringFlow(TcmsAppFactory host)
{
    public async Task FireAsync(Guid companyId, Guid scheduleId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        await scope.ServiceProvider.GetRequiredService<IRunScheduleFiring>().FireAsync(scheduleId, now, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> DueAsync(Guid companyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        return await scope.ServiceProvider.GetRequiredService<IRunScheduleFiring>().DueAsync(now, cancellationToken);
    }

    /// <summary>The due read with no company: the instance scope, where row-level security matches no schedule.</summary>
    public async Task<IReadOnlyList<Guid>> DueInTheInstanceScopeAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();
        return await scope.ServiceProvider.GetRequiredService<IRunScheduleFiring>().DueAsync(now, cancellationToken);
    }
}
