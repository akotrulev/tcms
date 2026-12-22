using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy;

/// <summary>Reads the four columns of the scope's <c>company</c> row, which is outside RLS, and keeps the answer.</summary>
internal sealed class CompanyModules(TcmsDbContext db, ICompanyContext company) : ICompanyModules
{
    private ModuleSwitches? read;

    public async Task<bool> IsOnAsync(CompanyModule module, CancellationToken cancellationToken) =>
        (await ReadAsync(cancellationToken)).IsOn(module);

    public async Task<ModuleSwitches> ReadAsync(CancellationToken cancellationToken)
    {
        // Not kept: a scope that has no company yet may still enter one.
        if (company.CompanyId is not { } companyId)
        {
            return ModuleSwitches.AllOff;
        }

        return read ??= await db.Set<Company>().AsNoTracking()
            .Where(found => found.Id == companyId)
            .Select(found => new ModuleSwitches(
                found.TimeEnabled, found.StaffingEnabled, found.ClientsEnabled, found.BillingEnabled))
            .SingleOrDefaultAsync(cancellationToken) ?? ModuleSwitches.AllOff;
    }
}
