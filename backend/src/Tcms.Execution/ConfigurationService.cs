using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Plans;
using Tcms.Tenancy.Persistence;
using ConfigurationEntity = Tcms.Execution.Persistence.Configuration;
using ConfigurationView = Tcms.Http.Contract.Configuration;

namespace Tcms.Execution;

/// <summary>
/// A project's configurations, the default first and the rest by name — the Java <c>ConfigurationService</c>.
/// </summary>
internal sealed class ConfigurationService(TcmsDbContext db, ProjectScope scope) : IConfigurationService
{
    /// <summary>The list operation: null (a 404) when the caller may not see the project.</summary>
    public async Task<IReadOnlyList<ConfigurationView>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.IsVisibleAsync(userId, projectId, cancellationToken) ? await OfAsync(projectId, cancellationToken) : null;

    /// <summary>Ungated, for a caller that has passed the project's gate.</summary>
    public async Task<IReadOnlyList<ConfigurationView>> OfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<ConfigurationEntity>().AsNoTracking()
            .Where(found => found.ProjectId == projectId)
            .OrderByDescending(found => found.IsDefault).ThenBy(found => found.Name).ThenBy(found => found.Id)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(found => new ConfigurationView(PlanCriteria.Attributes(found.Attributes), found.Id, found.IsDefault, found.Name))];
    }
}
