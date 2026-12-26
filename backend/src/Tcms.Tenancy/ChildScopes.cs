using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy;

/// <summary>
/// A pre-authentication read's DI scopes (plan 026 D24): the request's own company is entered at most once and may already
/// be a presented session's, so a federated sign-in or an invitation redemption reads before any company in a child
/// instance scope, and reads company-owned rows in a child scope entered in <em>that</em> company — resolved from
/// server-side data (an attempt row, a provider id, an invitation found by digest), never from a request value.
/// </summary>
/// <remarks>
/// <para>Moved here from <c>Tcms.Auth</c> by plan 026 B5, so <c>Tcms.Identity</c>'s redemption uses the same seam.</para>
/// <para>A request gives its own connection back before a second one is opened here (<see cref="RequestConnection"/>): a
/// pool full of requests that each held one and waited for another would deadlock.</para>
/// </remarks>
public sealed class ChildScopes(IServiceScopeFactory scopes)
{
    public Task<T> InInstanceAsync<T>(Func<IServiceProvider, Task<T>> work) => RunAsync(context => context.EnterInstance(), work);

    public Task<T> InCompanyAsync<T>(Guid companyId, Func<IServiceProvider, Task<T>> work) =>
        RunAsync(context => context.EnterCompany(companyId), work);

    private async Task<T> RunAsync<T>(Action<CompanyContext> enter, Func<IServiceProvider, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        await RequestConnection.ReleaseAsync();
        await using var scope = scopes.CreateAsyncScope();
        enter(scope.ServiceProvider.GetRequiredService<CompanyContext>());
        return await work(scope.ServiceProvider);
    }
}
