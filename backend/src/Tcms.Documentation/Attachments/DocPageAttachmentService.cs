using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Storage.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;

namespace Tcms.Documentation.Attachments;

/// <summary>
/// Files on a documentation page — the Java <c>DocPageAttachmentService</c>. A file is content, so both writes cost <c>project:contribute</c>,
/// with no authorship arm and no status arm, and a download costs what reading the page costs.
/// </summary>
internal sealed class DocPageAttachmentService(
    TcmsDbContext db,
    ProjectScope scope,
    IPeopleDirectory people,
    IAttachmentStore store,
    WriteSpan spans,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Contribute = "project:contribute";

    // backend/src/main/java/com/tcms/documentation/DocBlockRepository.java:77
    private const string BlocksReferencing = """
        SELECT COUNT(*) AS "Value"
          FROM doc_block b
         WHERE b.company_id = @companyId
           AND b.page_id = @pageId
           AND b.content ->> 'attachmentId' = @attachmentId
        """;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<PageFileWrite> AttachAsync(
        Guid userId, Guid projectId, Guid pageId, BlobUpload upload, CancellationToken cancellationToken)
    {
        var outcome = await spans.RunAsync(
            DocumentationTelemetry.FileUploadSpan, userId, projectId,
            new KeyValuePair<string, string>(DocumentationTelemetry.OwnerTag, DocumentationTelemetry.DocPageOwner),
            async () => await RefusalAsync(userId, projectId, cancellationToken)
                ?? await WriteAsync(userId, projectId, pageId, upload, cancellationToken));
        if (outcome is PageFileWrite.Attached)
        {
            DocumentationTelemetry.CountStoredFile(DocumentationTelemetry.DocPageOwner, upload.SizeBytes);
        }
        else
        {
            DocumentationTelemetry.CountRefusedFile(DocumentationTelemetry.DocPageOwner);
        }

        return outcome;
    }

    /// <summary>A hard delete of the row and the bytes, refused while an image block shows the file.</summary>
    public async Task<PageFileWrite> DeleteAsync(
        Guid userId, Guid projectId, Guid pageId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        if (await LivePageAsync(projectId, pageId, cancellationToken) is not { } page
            || await db.Set<AttachmentRow>()
                .OwnedById(AttachmentOwner.DocPage, page.Id, attachmentId)
                .SingleOrDefaultAsync(cancellationToken) is not { } row)
        {
            return new PageFileWrite.NotFound();
        }

        var referencing = await BlocksShowingAsync(page.Id, row.Id, cancellationToken);
        if (referencing > 0)
        {
            return new PageFileWrite.InUse(referencing);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Remove(row);
        Audit(page, userId, "doc_page.attachment.remove", row.Filename, null);
        await db.SaveChangesAsync(cancellationToken);
        store.Delete(row.StorageKey);
        await transaction.CommitAsync(cancellationToken);
        return new PageFileWrite.Deleted();
    }

    /// <summary>The bytes, for anybody who may read the page; null when the row or its file is gone.</summary>
    public async Task<FileDownload?> OpenAsync(
        Guid userId, Guid projectId, Guid pageId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await LivePageAsync(projectId, pageId, cancellationToken) is not { } page
            || await db.Set<AttachmentRow>().AsNoTracking()
                .OwnedById(AttachmentOwner.DocPage, page.Id, attachmentId)
                .SingleOrDefaultAsync(cancellationToken) is not { } row)
        {
            return null;
        }

        return store.Open(row.StorageKey) is { } blob ? new FileDownload(row.Filename, row.ContentType, blob) : null;
    }

    /// <summary>The bytes staged, then the row written and the bytes moved under its key in one transaction.</summary>
    private async Task<PageFileWrite> WriteAsync(
        Guid userId, Guid projectId, Guid pageId, BlobUpload upload, CancellationToken cancellationToken)
    {
        if (await LivePageAsync(projectId, pageId, cancellationToken) is not { } page)
        {
            return new PageFileWrite.NotFound();
        }

        var key = BlobUpload.Key(CompanyId, page.Id, ids);
        using var staged = await store.PutStreamAsync(key, upload.Content, cancellationToken);
        var row = AttachmentRow.ForDocPage(
            ids.NewId(), CompanyId, projectId, page.Id, key, upload, staged.Written, userId, time.GetUtcNow());
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Add(row);
        Audit(page, userId, "doc_page.attachment.add", row.Filename, row.SizeBytes);
        await db.SaveChangesAsync(cancellationToken);
        staged.Publish();
        await transaction.CommitAsync(cancellationToken);

        var uploaders = await people.ResolveAsync(CompanyId, [userId], cancellationToken);
        return new PageFileWrite.Attached(PageAttachments.ViewOf(projectId, page.Id, row, uploaders));
    }

    private async Task<PageFileWrite?> RefusalAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, Contribute, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => null,
            ProjectScope.Gate.Denied => new PageFileWrite.Forbidden(),
            _ => new PageFileWrite.NotFound(),
        };

    private Task<DocPageRow?> LivePageAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken) =>
        db.Set<DocPageRow>().AsNoTracking()
            .SingleOrDefaultAsync(page => page.Id == pageId && page.ProjectId == projectId && page.DeletedAt == null, cancellationToken);

    /// <summary>The reference lives inside a block's JSON, where no foreign key can hold it.</summary>
    private async Task<long> BlocksShowingAsync(Guid pageId, Guid attachmentId, CancellationToken cancellationToken) =>
        await db.Database
            .SqlQueryRaw<long>(
                BlocksReferencing,
                new NpgsqlParameter<Guid>("companyId", CompanyId),
                new NpgsqlParameter<Guid>("pageId", pageId),
                new NpgsqlParameter<string>("attachmentId", attachmentId.ToString()))
            .SingleAsync(cancellationToken);

    /// <summary>After a removal the filename here is the only statement that the file existed.</summary>
    private void Audit(DocPageRow page, Guid userId, string action, string filename, long? sizeBytes)
    {
        var changes = new JsonObject
        {
            ["key"] = page.Key,
            ["title"] = page.Title,
            ["status"] = page.Status,
            ["filename"] = filename,
        };
        if (sizeBytes is not null)
        {
            changes["sizeBytes"] = sizeBytes;
        }

        db.Add(AuditEventEntity.Record(
            ids.NewId(), page.CompanyId, page.ProjectId, userId, token.Token?.TokenId, action, "doc_page", [page.Id],
            changes.ToJsonString(), time.GetUtcNow()));
    }
}
