using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using BindingRow = Tcms.Integration.Persistence.TrackerBinding;

namespace Tcms.Integration.Tracker;

/// <summary>What a binding names, for the modules that may not see this one — the Java <c>TrackerBindings</c>.</summary>
internal sealed class TrackerBindings(TcmsDbContext db) : ITrackerBindingDirectory
{
    public Task<TrackerTarget?> ResolveAsync(Guid projectId, Guid bindingId, CancellationToken cancellationToken) =>
        db.Set<BindingRow>().AsNoTracking()
            .Where(binding => binding.Id == bindingId && binding.ProjectId == projectId)
            .Select(binding => new TrackerTarget(binding.Id, binding.Provider, binding.BaseUrl))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<TrackerTarget?> ForHostAsync(Guid projectId, string provider, string host, CancellationToken cancellationToken) =>
        db.Set<BindingRow>().AsNoTracking()
            .Where(binding => binding.ProjectId == projectId && binding.Provider == provider && binding.BaseUrl == host)
            .OrderByDescending(binding => binding.IsDefault).ThenBy(binding => binding.CreatedAt).ThenBy(binding => binding.Id)
            .Select(binding => new TrackerTarget(binding.Id, binding.Provider, binding.BaseUrl))
            .FirstOrDefaultAsync(cancellationToken);
}
