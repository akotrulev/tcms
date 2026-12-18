using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One DI scope of the host set to a company, inside a transaction on its <see cref="TcmsDbContext"/>: how a test calls a service
/// with no endpoint of its own. Without the transaction <c>app.current_company</c> is unset and row-level security answers no rows.
/// </summary>
public sealed class HostUnitOfWork(TcmsAppFactory host)
{
    public async Task<T> RunAsync<T>(Guid companyId, Func<IServiceProvider, Task<T>> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        var db = scope.ServiceProvider.GetRequiredService<TcmsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await work(scope.ServiceProvider);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
