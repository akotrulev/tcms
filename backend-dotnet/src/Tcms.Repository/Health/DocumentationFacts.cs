using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>DocumentationFacts</c>: the mirror of the documentation module's <c>doc_link</c> rows that point from a test case, as <c>case_doc_link</c>
/// (<c>queries.tsv</c> <c>DocumentationFacts.java:222</c> and <c>:224</c>), because this module may not read the documentation tables as entities
/// (plan 027 D5). Rewritten whole on every recompute: the DELETE and the INSERT run in the recompute's transaction, so a reader sees the old mirror or the new.
/// </summary>
/// <remarks>
/// The Java <c>pagesOfBlocks</c> (<c>:120</c>) is <c>ProposalClaims</c>'s query here (027 B5), the only place that used it.
/// </remarks>
internal sealed class DocumentationFacts(TcmsDbContext db)
{
    /// <summary>The longest block excerpt a mirror row keeps, an ellipsis included.</summary>
    public const int ExcerptLimit = 160;

    /// <summary>Rebuilds the mirror; the number of rows written.</summary>
    public async Task<int> RefreshCaseDocLinksAsync(CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync("DELETE FROM case_doc_link", cancellationToken);
        var limit = ExcerptLimit;
        var cut = ExcerptLimit - 1;
        return await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_doc_link (
                    id, company_id, case_id, target_kind, relationship,
                    page_id, page_key, page_title, block_id, block_excerpt,
                    external_repo, external_path, external_line_start, external_line_end,
                    external_commit_sha, external_url,
                    external_provider, external_issue_id, external_host, stale)
            SELECT l.id, c.company_id, c.id, l.target_kind, l.relationship,
                   p.id, p.key, p.title, b.id,
                   CASE WHEN length(flat.text) > {limit}
                        THEN btrim(left(flat.text, {cut})) || '…'
                        ELSE flat.text END,
                   NULL, NULL, NULL, NULL, NULL, NULL,
                   NULL, NULL, NULL,
                   coalesce(page_content.at, p.created_at)
                       > coalesce(case_content.at, c.created_at)
              FROM doc_link l
              JOIN doc_block b ON b.id = l.target_block_id
              JOIN doc_page  p ON p.id = b.page_id
              JOIN test_case c ON c.id = l.source_id
              LEFT JOIN LATERAL (
                       SELECT nullif(
                                  regexp_replace(
                                      btrim(b.content ->> 'text'), '\s+', ' ', 'g'),
                                  '') AS text
                   ) flat ON true
              LEFT JOIN LATERAL (
                       SELECT max(v.created_at) AS at
                         FROM doc_page_version v
                        WHERE v.page_id = p.id
                   ) page_content ON true
              LEFT JOIN LATERAL (
                       SELECT max(v.created_at) AS at
                         FROM test_case_version v
                        WHERE v.case_id = c.id
                   ) case_content ON true
             WHERE l.source_type = 'TEST_CASE'
               AND l.target_kind = 'DOC_BLOCK'
               AND c.deleted_at IS NULL
               AND p.deleted_at IS NULL
               AND p.project_id = c.project_id
            UNION ALL
            SELECT l.id, c.company_id, c.id, l.target_kind, l.relationship,
                   NULL, NULL, NULL, NULL, NULL,
                   l.external_repo, l.external_path, l.external_line_start,
                   l.external_line_end, l.external_commit_sha, l.external_url,
                   l.external_provider, l.external_issue_id, l.external_host,
                   false
              FROM doc_link l
              JOIN test_case c ON c.id = l.source_id
             WHERE l.source_type = 'TEST_CASE'
               AND l.target_kind <> 'DOC_BLOCK'
               AND c.deleted_at IS NULL
            """,
            cancellationToken);
    }
}
