using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using DocLinkRow = Tcms.Tracker.Persistence.IssueDocLink;
using DocLinkView = Tcms.Http.Contract.IssueDocLink;

namespace Tcms.Tracker.DocLinks;

/// <summary>
/// Reads <c>issue_doc_link</c>, the mirror, never documentation's own table — the Java <c>DocLinkService</c>. Gated on
/// visibility alone.
/// </summary>
internal sealed class DocLinkService(TcmsDbContext db, ProjectScope scope)
{
    /// <summary>Block links first, then external ones. Null when the key names nothing or its project is not reachable.</summary>
    public async Task<IReadOnlyList<DocLinkView>?> ListAsync(Guid userId, string key, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue
            || await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is null)
        {
            return null;
        }

        var links = await db.Set<DocLinkRow>().AsNoTracking()
            .Where(link => link.IssueId == issue.Id)
            .OrderBy(link => link.TargetKind).ThenBy(link => link.PageKey).ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);
        return links.Select(View).ToList();
    }

    internal static DocLinkView View(DocLinkRow link) =>
        new(
            blockExcerpt: link.BlockExcerpt,
            blockId: link.BlockId,
            externalUrl: link.ExternalUrl,
            id: link.Id,
            pageId: link.PageId,
            pageKey: link.PageKey,
            pageTitle: link.PageTitle,
            relationship: ContractEnum.Parse<IssueDocLinkRelationship>(link.Relationship),
            stale: link.Stale,
            targetKind: ContractEnum.Parse<IssueDocLinkTargetKind>(link.TargetKind));
}
