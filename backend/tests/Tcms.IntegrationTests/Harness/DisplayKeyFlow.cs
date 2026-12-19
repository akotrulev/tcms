using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Allocates display keys the way a module will: one DI scope of the host set to a company, inside a transaction
/// on that scope's <see cref="TcmsDbContext"/> that commits after the allocation — the row lock is held until
/// the rows that use the numbers commit.
/// </summary>
public sealed class DisplayKeyFlow(TcmsAppFactory host)
{
    public async Task<DisplayKeyAllocation> AllocateAsync(
        Guid companyId, DisplayKeyEntityType type, int count, CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        return await AllocateInTransactionAsync(scope.ServiceProvider, type, count, cancellationToken);
    }

    /// <summary><paramref name="times"/> allocations of <paramref name="count"/>, one after another, each committed.</summary>
    public async Task<IReadOnlyList<DisplayKeyAllocation>> AllocateRepeatedlyAsync(
        Guid companyId, DisplayKeyEntityType type, int count, int times, CancellationToken cancellationToken)
    {
        var allocations = new List<DisplayKeyAllocation>();
        for (var allocation = 0; allocation < times; allocation++)
        {
            allocations.Add(await AllocateAsync(companyId, type, count, cancellationToken));
        }

        return allocations;
    }

    /// <summary>
    /// An allocation in a scope whose company nobody set, asked of the allocator directly: opening a transaction
    /// first would be refused by the connection interceptor before the allocator ran, and prove nothing about it.
    /// </summary>
    public async Task<DisplayKeyAllocation> AllocateWithNoCompanyAsync(
        DisplayKeyEntityType type, int count, CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDisplayKeys>().AllocateAsync(type, count, cancellationToken);
    }

    private static async Task<DisplayKeyAllocation> AllocateInTransactionAsync(
        IServiceProvider services, DisplayKeyEntityType type, int count, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<TcmsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var allocation = await services.GetRequiredService<IDisplayKeys>().AllocateAsync(type, count, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return allocation;
    }
}
