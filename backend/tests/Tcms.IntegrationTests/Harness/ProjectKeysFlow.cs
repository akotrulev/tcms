using Microsoft.Extensions.DependencyInjection;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Allocates issue keys the way the tracker will (plan 026 Q5): one DI scope of the host set to a company, inside a
/// transaction on that scope's <see cref="TcmsDbContext"/> that commits after the allocation.
/// </summary>
public sealed class ProjectKeysFlow(TcmsAppFactory host)
{
    public async Task<ProjectKeyAllocation> AllocateAsync(Guid companyId, Guid projectId, int count, CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        var db = scope.ServiceProvider.GetRequiredService<TcmsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var allocation = await scope.ServiceProvider.GetRequiredService<IProjectKeys>().AllocateAsync(projectId, count, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return allocation;
    }
}
