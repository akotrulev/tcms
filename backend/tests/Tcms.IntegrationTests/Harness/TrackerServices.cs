using Microsoft.Extensions.DependencyInjection;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The tracker services of the .NET host, each call in one DI scope set to one company (plan 030 Q2): what the flows that drive them
/// stand on. The services are told who is asking; they check the gate themselves.
/// </summary>
public sealed class TrackerServices(TcmsAppFactory host, Guid companyId)
{
    public Task<TResult> CallAsync<TService, TResult>(Func<TService, Task<TResult>> call, CancellationToken cancellationToken)
        where TService : notnull
    {
        ArgumentNullException.ThrowIfNull(call);
        return new HostUnitOfWork(host).RunAsync(companyId, provider => call(provider.GetRequiredService<TService>()), cancellationToken);
    }
}
