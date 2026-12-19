namespace Tcms.Documentation.Pages;

/// <summary>Writing a documentation page. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IDocPageWriteService
{
    Task<DocPageWrite> CreateAsync(Guid userId, Guid projectId, DocPageBody body, string? idempotencyKey, CancellationToken cancellationToken);

    Task<DocPageWrite> SetStatusAsync(Guid userId, Guid projectId, Guid pageId, DocPageStatusBody body, CancellationToken cancellationToken);
}
