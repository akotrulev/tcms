using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>DocumentationSource</c>: the one place reporting names the documentation module's tables (plan 031 D7). The reads
/// run on the scope's connection and transaction.
/// </summary>
internal sealed class DocumentationSource(TcmsDbContext db) : IDocumentationSource
{
    public async Task<PageHeader?> FindPageAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken)
    {
        // DocumentationSource.java:77
        var rows = await db.Database.SqlQuery<PageHeader>($"""
            SELECT p.key AS "Key", p.title AS "Title", p.status AS "Status", p.current_version_no AS "VersionNo"
              FROM doc_page p
             WHERE p.project_id = {projectId}
               AND p.id = {pageId}
               AND p.deleted_at IS NULL
            """).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }

    /// <summary>The page's blocks in page order. A block with no <c>text</c> reads as empty.</summary>
    public async Task<IReadOnlyList<BlockRow>> BlocksAsync(Guid pageId, CancellationToken cancellationToken)
    {
        // DocumentationSource.java:121
        var rows = await db.Database.SqlQuery<StoredBlock>($"""
            SELECT b.id AS "Id", b.position AS "Position", b.block_type AS "BlockType",
                   b.content ->> 'text'  AS "Text",
                   b.content ->> 'level' AS "Level"
              FROM doc_block b
             WHERE b.page_id = {pageId}
             ORDER BY b.position, b.id
            """).ToListAsync(cancellationToken);
        return [.. rows.Select(BlockOf)];
    }

    /// <summary>For each of the page's blocks that a test case verifies, the verifying cases' ids.</summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>> VerifyingCasesByBlockAsync(
        Guid pageId, CancellationToken cancellationToken)
    {
        // DocumentationSource.java:176
        var rows = await db.Database.SqlQuery<VerifyingLink>($"""
            SELECT DISTINCT l.target_block_id AS "BlockId", l.source_id AS "CaseId"
              FROM doc_link l
              JOIN doc_block b ON b.id = l.target_block_id
             WHERE b.page_id = {pageId}
               AND l.target_kind = 'DOC_BLOCK'
               AND l.source_type = 'TEST_CASE'
               AND l.relationship = 'VERIFIES'
             ORDER BY l.target_block_id, l.source_id
            """).ToListAsync(cancellationToken);
        return rows.GroupBy(row => row.BlockId)
            .ToDictionary(block => block.Key, block => (IReadOnlyList<Guid>)[.. block.Select(row => row.CaseId)]);
    }

    internal static BlockRow BlockOf(StoredBlock row) =>
        new(row.Id, row.Position, row.BlockType, row.Text ?? "", LevelOf(row.Level));

    /// <summary><c>content ->> 'level'</c> is free JSON: anything that is not an integer is no level, never an error.</summary>
    internal static int? LevelOf(string? value) =>
        int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var level) ? level : null;

    internal sealed record StoredBlock(Guid Id, int Position, string BlockType, string? Text, string? Level);

    private sealed record VerifyingLink(Guid BlockId, Guid CaseId);
}
