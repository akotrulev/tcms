using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Plans;
using Tcms.Tenancy.Persistence;
using ConfigurationEntity = Tcms.Execution.Persistence.Configuration;
using ConfigurationView = Tcms.Http.Contract.Configuration;

namespace Tcms.Execution;

/// <summary>
/// A project's configurations, the default first and the rest by name — the Java <c>ConfigurationService</c>'s ungated read. Its
/// gated list operation arrives with the runs (plan 028 B4).
/// </summary>
internal sealed class ConfigurationService(TcmsDbContext db)
{
    public async Task<IReadOnlyList<ConfigurationView>> OfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<ConfigurationEntity>().AsNoTracking()
            .Where(found => found.ProjectId == projectId)
            .OrderByDescending(found => found.IsDefault).ThenBy(found => found.Name).ThenBy(found => found.Id)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(found => new ConfigurationView(PlanCriteria.Attributes(found.Attributes), found.Id, found.IsDefault, found.Name))];
    }
}
