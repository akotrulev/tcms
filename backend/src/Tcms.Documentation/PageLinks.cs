using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Documentation;

/// <summary>The links into one page's blocks and the coverage marker of each verified block — the Java <c>BlockLinks.PageLinks</c>.</summary>
internal sealed class PageLinks
{
    private readonly IReadOnlyDictionary<Guid, IReadOnlyList<BlockLink>> links;
    private readonly IReadOnlyDictionary<Guid, Coverage> coverage;

    private PageLinks(IReadOnlyDictionary<Guid, IReadOnlyList<BlockLink>> links, IReadOnlyDictionary<Guid, Coverage> coverage)
    {
        this.links = links;
        this.coverage = coverage;
    }

    public static PageLinks None { get; } =
        new(new Dictionary<Guid, IReadOnlyList<BlockLink>>(), new Dictionary<Guid, Coverage>());

    public IReadOnlyList<BlockLink> Of(Guid blockId) => links.GetValueOrDefault(blockId, []);

    /// <summary>Null for a block no case verifies: a zeroed marker would read as "not tested".</summary>
    public Coverage? MarkerOf(Guid blockId) => coverage.GetValueOrDefault(blockId);

    /// <summary>
    /// A link whose source does not resolve is left out of both the bullets and the marker. A case linked twice is counted once;
    /// a result that is neither passed nor failed is "not run", so the three counts sum to the linked cases.
    /// </summary>
    /// <param name="rows">In bullet order: block, source type, source id.</param>
    /// <param name="sources">The resolved sources, by source id.</param>
    /// <param name="lastResultKinds">The last result kind of each executed case.</param>
    public static PageLinks Assemble(
        IReadOnlyList<BlockLinkRow> rows,
        IReadOnlyDictionary<Guid, CatalogueRef> sources,
        IReadOnlyDictionary<Guid, string> lastResultKinds)
    {
        var resolved = rows.Where(row => sources.ContainsKey(row.SourceId)).ToList();
        var bullets = resolved
            .GroupBy(row => row.BlockId)
            .ToDictionary(
                block => block.Key,
                IReadOnlyList<BlockLink> (block) => [.. block.Select(row => Bullet(row, sources[row.SourceId]))]);
        var markers = resolved
            .Where(IsVerifyingCase)
            .GroupBy(row => row.BlockId)
            .ToDictionary(
                block => block.Key,
                block => Marker([.. block.Select(row => row.SourceId).Distinct()], sources, lastResultKinds));
        return new PageLinks(bullets, markers);
    }

    public static bool IsVerifyingCase(BlockLinkRow row) =>
        row.SourceType == LinkSourceTypes.TestCase && row.Relationship == LinkRelationships.Verifies;

    private static BlockLink Bullet(BlockLinkRow row, CatalogueRef source) =>
        new(
            id: row.Id,
            relationship: ContractEnum.Parse<BlockLinkRelationship>(row.Relationship),
            sourceId: source.Id,
            sourceKey: source.Key,
            sourceTitle: source.Title,
            sourceType: ContractEnum.Parse<BlockLinkSourceType>(row.SourceType));

    private static Coverage Marker(
        IReadOnlyList<Guid> caseIds, IReadOnlyDictionary<Guid, CatalogueRef> sources, IReadOnlyDictionary<Guid, string> lastResultKinds)
    {
        var passed = caseIds.Count(id => lastResultKinds.GetValueOrDefault(id) == "PASSED");
        var failed = caseIds.Count(id => lastResultKinds.GetValueOrDefault(id) == "FAILED");
        return new Coverage(
            caseKeys: [.. caseIds.Select(id => sources[id].Key)],
            failed: failed,
            linkedCases: caseIds.Count,
            notRun: caseIds.Count - passed - failed,
            passed: passed);
    }
}

/// <summary>A link into one of a page's blocks, as the page read needs it.</summary>
internal sealed record BlockLinkRow(Guid Id, Guid BlockId, string SourceType, Guid SourceId, string Relationship);
