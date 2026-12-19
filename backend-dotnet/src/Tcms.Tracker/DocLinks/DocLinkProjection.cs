using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.DocLinks;

/// <summary>
/// The only writer of <c>issue_doc_link</c> — the Java <c>DocLinkProjection</c> with its <c>IssueDocLinkFacts</c>, the one place
/// this module names a documentation table.
/// </summary>
/// <remarks>
/// Delete then insert, in one transaction: an upsert cannot express a withdrawn link, which is the ordinary case. No company
/// predicate: RLS bounds both statements to the open company. A link into a sibling project's page is dropped, so its title is
/// never shown to a reader without that project.
/// </remarks>
internal sealed class DocLinkProjection(TcmsDbContext db, ICompanyContext companyContext) : IDocLinkProjection
{
    private const int ExcerptLimit = 200;

    public async Task<int> RefreshAsync(CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.DocLinksRefreshSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        try
        {
            var links = await RebuildAsync(cancellationToken);
            activity?.SetTag(TrackerTelemetry.RowsTag, links);
            return links;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<int> RebuildAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);

        // backend/src/main/java/com/tcms/tracker/IssueDocLinkFacts.java:122
        await db.Database.ExecuteSqlRawAsync("DELETE FROM issue_doc_link", cancellationToken);

        // backend/src/main/java/com/tcms/tracker/IssueDocLinkFacts.java:124
        var links = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO issue_doc_link (
                    id, company_id, issue_id, target_kind, relationship,
                    page_id, page_key, page_title, block_id, block_excerpt,
                    external_repo, external_path, external_line_start, external_line_end,
                    external_commit_sha, external_url,
                    external_provider, external_issue_id, external_host, stale)
            SELECT l.id, i.company_id, i.id, l.target_kind, l.relationship,
                   p.id, p.key, p.title, b.id,
                   CASE WHEN length(flat.text) > {ExcerptLimit}
                        THEN btrim(left(flat.text, {ExcerptLimit - 1})) || '…'
                        ELSE flat.text END,
                   NULL, NULL, NULL, NULL, NULL, NULL,
                   NULL, NULL, NULL,
                   coalesce(page_content.at, p.created_at) > i.updated_at
              FROM doc_link l
              JOIN doc_block b ON b.id = l.target_block_id
              JOIN doc_page  p ON p.id = b.page_id
              JOIN issue     i ON i.id = l.source_id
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
             WHERE l.source_type = 'ISSUE'
               AND l.target_kind = 'DOC_BLOCK'
               AND i.deleted_at IS NULL
               AND p.deleted_at IS NULL
               AND p.project_id = i.project_id

            UNION ALL

            SELECT l.id, i.company_id, i.id, l.target_kind, l.relationship,
                   NULL, NULL, NULL, NULL, NULL,
                   l.external_repo, l.external_path, l.external_line_start,
                   l.external_line_end, l.external_commit_sha, l.external_url,
                   l.external_provider, l.external_issue_id, l.external_host,
                   false
              FROM doc_link l
              JOIN issue i ON i.id = l.source_id
             WHERE l.source_type = 'ISSUE'
               AND l.target_kind <> 'DOC_BLOCK'
               AND i.deleted_at IS NULL
            """,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return links;
    }
}
