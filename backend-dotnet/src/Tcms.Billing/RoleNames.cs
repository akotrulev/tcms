using Microsoft.EntityFrameworkCore;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Billing;

/// <summary>The role catalogue: instance-level reference data, so no company narrows it. A name is unique (<c>uq_role_name</c>).</summary>
internal sealed class RoleNames(TcmsDbContext db)
{
    public async Task<IReadOnlyDictionary<Guid, string>> ByIdAsync(CancellationToken cancellationToken) =>
        await db.Set<Role>().AsNoTracking().ToDictionaryAsync(role => role.Id, role => role.Name, cancellationToken);
}
