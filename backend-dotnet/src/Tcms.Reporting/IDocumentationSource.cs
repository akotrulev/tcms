namespace Tcms.Reporting;

/// <summary>What a report reads of the documentation module's tables: the Java <c>DocumentationSource</c>.</summary>
public interface IDocumentationSource
{
    /// <summary>The live page a coverage report is computed over, or null when this project has no such page.</summary>
    Task<PageHeader?> FindPageAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken);
}
