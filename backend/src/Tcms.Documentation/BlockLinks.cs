using Microsoft.EntityFrameworkCore;
using Tcms.Documentation.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Documentation;

/// <summary>The Java <c>BlockLinks</c>: a page's links and coverage, in one query per fact and never one per block.</summary>
internal sealed class BlockLinks(TcmsDbContext db, CatalogueFacts catalogue)
{
    public async Task<PageLinks> ForPageAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<DocLink>().AsNoTracking()
            .Where(link => db.Set<DocBlock>().Any(block => block.Id == link.TargetBlockId && block.PageId == pageId))
            .OrderBy(link => link.TargetBlockId).ThenBy(link => link.SourceType).ThenBy(link => link.SourceId).ThenBy(link => link.Id)
            .Select(link => new BlockLinkRow(
                link.Id, link.TargetBlockId.GetValueOrDefault(), link.SourceType, link.SourceId, link.Relationship))
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return PageLinks.None;
        }

        var sources = new Dictionary<Guid, CatalogueRef>();
        foreach (var type in rows.GroupBy(link => link.SourceType))
        {
            var found = await catalogue.ResolveAsync(
                projectId, type.Key, [.. type.Select(link => link.SourceId).Distinct()], cancellationToken);
            foreach (var source in found.Values)
            {
                sources[source.Id] = source;
            }
        }

        Guid[] verifiers = [.. rows.Where(PageLinks.IsVerifyingCase).Select(link => link.SourceId).Distinct()];
        var kinds = verifiers.Length == 0
            ? new Dictionary<Guid, string>()
            : await catalogue.LastResultKindsAsync(projectId, verifiers, cancellationToken);
        return PageLinks.Assemble(rows, sources, kinds);
    }
}
