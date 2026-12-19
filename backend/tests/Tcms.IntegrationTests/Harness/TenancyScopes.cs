using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Opens a DI scope of the host, sets its company once — a company, the instance, or deliberately nothing —
/// and hands its <see cref="TcmsDbContext"/> to the work. The scope is the .NET company context (plan 025 §5):
/// what the work sees is what a request or a job in that scope would see.
/// </summary>
public sealed class TenancyScopes(IServiceScopeFactory scopes)
{
    public Task<T> InCompanyAsync<T>(Guid companyId, Func<TcmsDbContext, Task<T>> work) =>
        RunAsync(context => context.EnterCompany(companyId), work);

    public Task<T> InInstanceAsync<T>(Func<TcmsDbContext, Task<T>> work) =>
        RunAsync(context => context.EnterInstance(), work);

    /// <summary>A scope whose company nobody set — what a forgotten <c>EnterCompany</c> looks like.</summary>
    public Task<T> UnsetAsync<T>(Func<TcmsDbContext, Task<T>> work) =>
        RunAsync(_ => { }, work);

    /// <summary>A scope's own view of its company, for the work that never touches the database.</summary>
    public async Task<T> ReadContextAsync<T>(Action<CompanyContext> enter, Func<ICompanyContext, T> read)
    {
        await using var scope = scopes.CreateAsyncScope();
        enter(scope.ServiceProvider.GetRequiredService<CompanyContext>());
        return read(scope.ServiceProvider.GetRequiredService<ICompanyContext>());
    }

    private async Task<T> RunAsync<T>(Action<CompanyContext> enter, Func<TcmsDbContext, Task<T>> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        enter(scope.ServiceProvider.GetRequiredService<CompanyContext>());
        return await work(scope.ServiceProvider.GetRequiredService<TcmsDbContext>());
    }
}
