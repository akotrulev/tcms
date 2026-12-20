using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Jobs;
using Tcms.Tracker.Imports;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The reaper's per-company half, driven as its job drives it (plan 030 D3): in the company's scope, with no transaction
/// around it, so the reaper opens its own.
/// </summary>
public sealed class ImportReapFlow(TcmsAppFactory host)
{
    /// <returns>How many runs the sweep failed.</returns>
    public async Task<int> ReapAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var reaped = 0;
        await host.Services.GetRequiredService<CompanyJobScope>().RunInCompanyAsync(
            companyId,
            async (services, token) => reaped = await services.GetRequiredService<IImportReaper>().ReapOpenCompanyAsync(token),
            cancellationToken);
        return reaped;
    }
}
