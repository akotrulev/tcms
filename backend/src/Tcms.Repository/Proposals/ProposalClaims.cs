using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Proposals;

/// <summary>
/// Whether the blocks a proposal claims to verify are still live statements of this project — the one question about the documentation tables
/// this module asks (the Java <c>DocumentationFacts.pagesOfBlocks</c>). Raw SQL over tables <c>Tcms.Repository</c> does not map (plan 027 D5), since
/// a second mapping of another module's table drifts from its owner's.
/// </summary>
internal sealed class ProposalClaims(TcmsDbContext db)
{
    /// <summary>The page each of <paramref name="blockIds"/> is on, for the blocks that exist on a live page of <paramref name="projectId"/>.</summary>
    public async Task<IReadOnlyDictionary<Guid, Guid>> PagesOfBlocksAsync(
        Guid projectId, IReadOnlyCollection<Guid> blockIds, CancellationToken cancellationToken)
    {
        if (blockIds.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        var ids = blockIds.ToArray();
        var rows = await db.Database.SqlQuery<BlockPage>(
            $"""
             SELECT b.id AS "BlockId", p.id AS "PageId"
               FROM doc_block b
               JOIN doc_page p ON p.id = b.page_id
              WHERE b.id = ANY({ids})
                AND p.project_id = {projectId}
                AND p.deleted_at IS NULL
             """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.BlockId, row => row.PageId);
    }

    /// <summary>The field errors for every claim whose block is gone or is on another page than the one named; empty when all of them hold.</summary>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> ErrorsAsync(
        Guid projectId, IReadOnlyList<ProposalClaim> claims, CancellationToken cancellationToken) =>
        Judge(claims, await PagesOfBlocksAsync(projectId, [.. claims.Select(claim => claim.BlockId).Distinct()], cancellationToken));

    /// <summary>The judgement alone, over the pages the blocks were found on: a block absent from <paramref name="pageByBlock"/> is gone from the project.</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyList<string>> Judge(
        IReadOnlyList<ProposalClaim> claims, IReadOnlyDictionary<Guid, Guid> pageByBlock)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        for (var index = 0; index < claims.Count; index++)
        {
            if (!pageByBlock.TryGetValue(claims[index].BlockId, out var actualPage))
            {
                errors[$"verifies[{index}].blockId"] =
                    ["This requirement is no longer in this project's documentation. Remove the claim, or reject the proposal."];
            }
            else if (actualPage != claims[index].PageId)
            {
                errors[$"verifies[{index}].blockId"] =
                    ["This block is not on the page the proposal named. Remove the claim, or reject the proposal."];
            }
        }

        return errors;
    }

    private sealed record BlockPage(Guid BlockId, Guid PageId);
}
