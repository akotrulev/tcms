using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using DocBlockRow = Tcms.Documentation.Persistence.DocBlock;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;
using DocPageView = Tcms.Http.Contract.DocPage;

namespace Tcms.Documentation.Pages;

/// <summary>
/// The page reads — the Java <c>DocPageService</c>. The gate is the project read gate and no <c>doc:</c> key; null is the bodiless
/// 404 of a project the caller cannot reach, or of a page that is not a live one of it.
/// </summary>
internal sealed class DocPageService(
    TcmsDbContext db, ProjectScope scope, BlockLinks blockLinks, PageAttachments attachments, ICompanyContext companyContext)
{
    private const int MaxHits = 50;

    // backend/src/main/java/com/tcms/documentation/DocPageRepository.java:171. SqlQueryRaw reads braces as placeholders, so the
    // text-extraction operator's '{}' is doubled.
    private const string Search = """
        SELECT p.id AS "PageId",
               ts_headline('english'::regconfig,
                           body.text,
                           websearch_to_tsquery('english'::regconfig, @q),
                           'MaxFragments=2, MaxWords=24, MinWords=10, StartSel="", StopSel=""') AS "Snippet"
          FROM doc_page p
          LEFT JOIN LATERAL (
               SELECT string_agg(v.value #>> '{{}}', ' ' ORDER BY b.position, v.ordinality) AS text
                 FROM doc_block b
                 CROSS JOIN LATERAL jsonb_path_query(b.content, '$.**')
                      WITH ORDINALITY AS v(value, ordinality)
                WHERE b.page_id = p.id
                  AND jsonb_typeof(v.value) = 'string'
          ) body ON TRUE
         WHERE p.company_id = @companyId
           AND p.project_id = @projectId
           AND p.deleted_at IS NULL
           AND p.search_vector @@ websearch_to_tsquery('english'::regconfig, @q)
         ORDER BY ts_rank_cd(p.search_vector,
                             websearch_to_tsquery('english'::regconfig, @q)) DESC,
                  p.updated_at DESC,
                  p.id
         LIMIT @limit
        """;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<IReadOnlyList<DocPageSummary>?> TreeAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var pages = await Live(projectId).OrderBy(page => page.Path).ToListAsync(cancellationToken);
        return [.. pages.Select(DocPageViews.Summary)];
    }

    /// <summary>Best first, in the order the ranking query gave; archived pages are found, deleted ones are not.</summary>
    public async Task<IReadOnlyList<DocPageSearchHit>?> SearchAsync(
        Guid userId, Guid projectId, string query, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        using var activity = DocumentationTelemetry.Source.StartActivity(DocumentationTelemetry.PageSearchSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        var ranked = await db.Database
            .SqlQueryRaw<RankedPage>(
                Search,
                new NpgsqlParameter<string>("q", query),
                new NpgsqlParameter<Guid>("companyId", CompanyId),
                new NpgsqlParameter<Guid>("projectId", projectId),
                new NpgsqlParameter<int>("limit", MaxHits))
            .ToListAsync(cancellationToken);
        activity?.SetTag(DocumentationTelemetry.HitsTag, ranked.Count);
        if (ranked.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. ranked.Select(hit => hit.PageId)];
        var pages = await Live(projectId).Where(page => ids.Contains(page.Id)).ToDictionaryAsync(page => page.Id, cancellationToken);
        return
        [
            .. ranked.Where(hit => pages.ContainsKey(hit.PageId))
                .Select(hit => DocPageViews.SearchHit(pages[hit.PageId], hit.Snippet)),
        ];
    }

    public async Task<DocPageView?> FindAsync(Guid userId, Guid projectId, Guid pageId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await Live(projectId).SingleOrDefaultAsync(page => page.Id == pageId, cancellationToken) is not { } found)
        {
            return null;
        }

        return await RenderAsync(found, cancellationToken);
    }

    /// <summary>A page as its detail read serves it: blocks, each block's links and coverage, and the files. Ungated.</summary>
    public async Task<DocPageView> RenderAsync(DocPageRow page, CancellationToken cancellationToken)
    {
        var blocks = await db.Set<DocBlockRow>().AsNoTracking().Where(block => block.PageId == page.Id).ToListAsync(cancellationToken);
        return DocPageViews.Detail(
            page,
            blocks,
            await blockLinks.ForPageAsync(page.ProjectId, page.Id, cancellationToken),
            await attachments.ForPageAsync(CompanyId, page.ProjectId, page.Id, cancellationToken));
    }

    private IQueryable<DocPageRow> Live(Guid projectId) =>
        db.Set<DocPageRow>().AsNoTracking().Where(page => page.ProjectId == projectId && page.DeletedAt == null);

    private sealed record RankedPage(Guid PageId, string? Snippet);
}
