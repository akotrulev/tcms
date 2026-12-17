namespace Tcms.Project;

/// <summary>
/// What tracker a binding names — the Java <c>TrackerBindingDirectory</c>, asked by execution and documentation, which may not
/// see <c>integration</c>, the module that answers (plan 029). <see cref="Pending.PendingTrackerBindingDirectory"/> until
/// then. It resolves and does not authorize: the caller has gated the project.
/// </summary>
public interface ITrackerBindingDirectory
{
    /// <summary>
    /// The provider and host binding <paramref name="bindingId"/> names in <paramref name="projectId"/>, or null — one answer
    /// for a sibling project's binding, a deleted one and one that never existed, so the endpoint is no oracle.
    /// </summary>
    Task<TrackerTarget?> ResolveAsync(Guid projectId, Guid bindingId, CancellationToken cancellationToken);

    /// <summary>
    /// The binding <paramref name="projectId"/> has for a provider and host now (the default first, then the oldest), or null
    /// when the binding a link was made through has since been deleted.
    /// </summary>
    Task<TrackerTarget?> ForHostAsync(Guid projectId, string provider, string host, CancellationToken cancellationToken);
}
