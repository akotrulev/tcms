using Microsoft.Extensions.DependencyInjection;
using Tcms.Reporting;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Drives the fact-log and rollup refreshes as their callers do (plan 031 Q1): each call is one DI scope of the host set to
/// one company, with no transaction of this flow's, because the unit of work is the service's own (the Java's
/// <c>@Transactional</c> on <c>refresh()</c>).
/// </summary>
public sealed class ReportingRefreshFlow(TcmsAppFactory host)
{
    public Task<int> FactsAsync(Guid companyId, CancellationToken cancellationToken) =>
        RunAsync<IExecutionFactRefresh>(
            company => company.EnterCompany(companyId), refresh => refresh.RefreshAsync(cancellationToken));

    public Task<int> RollupsAsync(Guid companyId, CancellationToken cancellationToken) =>
        RunAsync<IRollupRefresh>(
            company => company.EnterCompany(companyId), refresh => refresh.RefreshAsync(cancellationToken));

    /// <summary>A fact refresh from a scope whose company nobody set.</summary>
    public Task<int> FactsWithNoCompanyAsync(CancellationToken cancellationToken) =>
        RunAsync<IExecutionFactRefresh>(_ => { }, refresh => refresh.RefreshAsync(cancellationToken));

    /// <summary>A fact refresh from the instance scope, where every statement would match no row.</summary>
    public Task<int> FactsInTheInstanceScopeAsync(CancellationToken cancellationToken) =>
        RunAsync<IExecutionFactRefresh>(company => company.EnterInstance(), refresh => refresh.RefreshAsync(cancellationToken));

    public Task<int> RollupsWithNoCompanyAsync(CancellationToken cancellationToken) =>
        RunAsync<IRollupRefresh>(_ => { }, refresh => refresh.RefreshAsync(cancellationToken));

    public Task<int> RollupsInTheInstanceScopeAsync(CancellationToken cancellationToken) =>
        RunAsync<IRollupRefresh>(company => company.EnterInstance(), refresh => refresh.RefreshAsync(cancellationToken));

    private async Task<int> RunAsync<TService>(Action<CompanyContext> enter, Func<TService, Task<int>> refresh)
        where TService : notnull
    {
        await using var scope = host.Services.CreateAsyncScope();
        enter(scope.ServiceProvider.GetRequiredService<CompanyContext>());
        return await refresh(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
