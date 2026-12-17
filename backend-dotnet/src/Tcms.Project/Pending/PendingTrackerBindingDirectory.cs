namespace Tcms.Project.Pending;

/// <summary>
/// Plan 026 B8's stand-in for plan 029's <c>TrackerBindings</c>. Its callers (execution's defect links, documentation's issue
/// links) are ported by 028 and 029, so nothing in this plan reaches it.
/// </summary>
internal sealed class PendingTrackerBindingDirectory : ITrackerBindingDirectory
{
    public Task<TrackerTarget?> ResolveAsync(Guid projectId, Guid bindingId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("029");

    public Task<TrackerTarget?> ForHostAsync(Guid projectId, string provider, string host, CancellationToken cancellationToken) =>
        throw new NotImplementedException("029");
}
