using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Storage.Persistence;
using Tcms.Tenancy.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using AttachmentView = Tcms.Http.Contract.Attachment;

namespace Tcms.Documentation;

/// <summary>The Java <c>PageAttachments</c>: a page's files as the API serves them, oldest first. The one place the content url is built.</summary>
internal sealed class PageAttachments(TcmsDbContext db, IPeopleDirectory people)
{
    public async Task<IReadOnlyList<AttachmentView>> ForPageAsync(
        Guid companyId, Guid projectId, Guid pageId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<AttachmentRow>().AsNoTracking()
            .OwnedBy(AttachmentOwner.DocPage, [pageId])
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return [];
        }

        var uploaders = await people.ResolveAsync(
            companyId, [.. rows.Select(row => row.CreatedBy).OfType<Guid>().Distinct()], cancellationToken);
        return [.. rows.Select(row => ViewOf(projectId, pageId, row, uploaders))];
    }

    internal static AttachmentView ViewOf(
        Guid projectId, Guid pageId, AttachmentRow row, IReadOnlyDictionary<Guid, UserRef> uploaders) =>
        new(
            commentId: null,
            contentType: row.ContentType,
            filename: row.Filename,
            id: row.Id,
            sizeBytes: row.SizeBytes,
            url: $"/api/v1/projects/{projectId:D}/doc-pages/{pageId:D}/attachments/{row.Id:D}/content",
            uploadedAt: Instant.Of(row.CreatedAt),
            uploadedBy: row.CreatedBy is { } uploader ? uploaders.GetValueOrDefault(uploader) : null);
}
