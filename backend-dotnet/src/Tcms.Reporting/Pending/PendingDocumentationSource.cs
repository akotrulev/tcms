namespace Tcms.Reporting.Pending;

internal sealed class PendingDocumentationSource : IDocumentationSource
{
    public Task<PageHeader?> FindPageAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");
}
