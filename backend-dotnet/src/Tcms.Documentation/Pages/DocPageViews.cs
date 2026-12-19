using Tcms.Http;
using Tcms.Http.Contract;
using AttachmentView = Tcms.Http.Contract.Attachment;
using DocBlockRow = Tcms.Documentation.Persistence.DocBlock;
using DocBlockView = Tcms.Http.Contract.DocBlock;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;
using DocPageView = Tcms.Http.Contract.DocPage;

namespace Tcms.Documentation.Pages;

/// <summary>Page rows as the API serves them — the Java <c>Doc*View.of</c> factories.</summary>
internal static class DocPageViews
{
    public static DocPageSummary Summary(DocPageRow page) =>
        new(
            id: page.Id,
            key: page.Key,
            parentId: page.ParentId,
            slug: page.Slug,
            status: ContractEnum.Parse<DocPageSummaryStatus>(page.Status),
            subjectId: page.SubjectId,
            subjectType: SubjectTypeOf(page),
            title: page.Title,
            updatedAt: Instant.Of(page.UpdatedAt));

    public static DocPageSearchHit SearchHit(DocPageRow page, string? snippet) =>
        new(
            id: page.Id,
            key: page.Key,
            parentId: page.ParentId,
            slug: page.Slug,
            snippet: snippet,
            status: ContractEnum.Parse<DocPageSummaryStatus>(page.Status),
            subjectId: page.SubjectId,
            subjectType: SubjectTypeOf(page),
            title: page.Title,
            updatedAt: Instant.Of(page.UpdatedAt));

    public static DocPageView Detail(
        DocPageRow page, IEnumerable<DocBlockRow> blocks, PageLinks links, IReadOnlyList<AttachmentView> attachments) =>
        new(
            attachments: attachments,
            blocks: [.. blocks.OrderBy(block => block.Position).Select(block => Block(block, links))],
            currentVersionNo: page.CurrentVersionNo,
            id: page.Id,
            key: page.Key,
            lockVersion: checked((int)page.LockVersion),
            parentId: page.ParentId,
            slug: page.Slug,
            status: ContractEnum.Parse<DocPageSummaryStatus>(page.Status),
            subjectId: page.SubjectId,
            subjectType: SubjectTypeOf(page),
            title: page.Title,
            updatedAt: Instant.Of(page.UpdatedAt));

    private static DocPageSummarySubjectType? SubjectTypeOf(DocPageRow page) =>
        page.SubjectType is { } type ? ContractEnum.Parse<DocPageSummarySubjectType>(type) : null;

    private static DocBlockView Block(DocBlockRow row, PageLinks links)
    {
        var content = BlockContent.Read(row.Content);
        return new DocBlockView(
            attachmentId: content.AttachmentId,
            blockType: ContractEnum.Parse<DocBlockBlockType>(row.BlockType),
            coverage: links.MarkerOf(row.Id),
            id: row.Id,
            level: content.Level,
            links: links.Of(row.Id),
            position: row.Position,
            rows: content.Rows,
            text: content.Text);
    }
}
