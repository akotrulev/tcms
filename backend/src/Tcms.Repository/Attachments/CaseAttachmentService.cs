using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Repository.Cases;
using Tcms.Repository.Suites;
using Tcms.Storage;
using Tcms.Storage.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AttachmentEntity = Tcms.Storage.Persistence.Attachment;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Repository.Attachments;

/// <summary>
/// Files on a test case's definition: attach, download, remove (the Java <c>CaseAttachmentService</c>).
/// </summary>
/// <remarks>
/// <para>
/// The gate is <c>project:contribute</c> on both writes, with no authorship arm: a file is part of the case definition, which <c>project:contribute</c> already owns
/// wholesale, so removing a screenshot must not be stricter than removing the step that references it. The download costs nothing beyond reading
/// the case — there is no <c>attachment:read</c> and must not be.
/// </para>
/// <para>
/// The bytes are staged first, then the row is written and they are moved under its key inside one transaction: a filesystem does not roll
/// back, so a failed insert leaves no bytes and a failed move leaves no row. Delete is hard: a file removed on request has
/// to leave the disk, and a soft-deleted row pointing at retained bytes is a deletion that did not delete.
/// </para>
/// </remarks>
internal sealed class CaseAttachmentService(
    TcmsDbContext db,
    ProjectScope scope,
    CaseOwners owners,
    IAttachmentStore store,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Contribute = "project:contribute";
    private const string AuditTarget = "test_case";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<AttachmentWrite> AttachAsync(
        Guid userId, Guid projectId, Guid caseId, BlobUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        using var activity = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.AttachmentUploadSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await WriteAsync(userId, projectId, caseId, upload, cancellationToken),
                ProjectScope.Gate.Denied => new AttachmentWrite.Forbidden(),
                _ => (AttachmentWrite)new AttachmentWrite.NotFound(),
            };
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            if (outcome is AttachmentWrite.Attached)
            {
                RepositoryTelemetry.AttachmentSize.Record(upload.SizeBytes);
            }

            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    public async Task<AttachmentWrite> DeleteAsync(
        Guid userId, Guid projectId, Guid caseId, Guid attachmentId, CancellationToken cancellationToken) =>
        await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await RemoveAsync(userId, projectId, caseId, attachmentId, cancellationToken),
            ProjectScope.Gate.Denied => new AttachmentWrite.Forbidden(),
            _ => new AttachmentWrite.NotFound(),
        };

    /// <summary>
    /// The bytes, for anybody who may read the case. Null when the row exists and its file does not — the orphan the write ordering produces on
    /// purpose; 404 is the honest answer, where an empty 200 would hand the browser a corrupt file.
    /// </summary>
    public async Task<AttachmentDownload?> OpenAsync(
        Guid userId, Guid projectId, Guid caseId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } testCase)
        {
            return null;
        }

        var row = await db.Set<AttachmentEntity>().AsNoTracking().OwnedById(AttachmentOwner.Case, testCase.Id, attachmentId).FirstOrDefaultAsync(cancellationToken);
        return row is not null && store.Open(row.StorageKey) is { } blob ? new AttachmentDownload(row.Filename, row.ContentType, blob) : null;
    }

    private async Task<AttachmentWrite> WriteAsync(
        Guid userId, Guid projectId, Guid caseId, BlobUpload upload, CancellationToken cancellationToken)
    {
        if (await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } testCase)
        {
            return new AttachmentWrite.NotFound();
        }

        if (upload.SizeBytes <= 0)
        {
            return new AttachmentWrite.Invalid("file", "Choose a file to attach.");
        }

        var now = time.GetUtcNow();
        var key = BlobUpload.Key(CompanyId, testCase.Id, ids);
        using var staged = await store.PutStreamAsync(key, upload.Content, cancellationToken);
        var row = AttachmentEntity.ForCase(ids.NewId(), CompanyId, projectId, testCase.Id, key, upload, staged.Written, userId, now);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Add(row);
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, "case.attachment.add", AuditTarget, [testCase.Id],
            new JsonObject { ["key"] = testCase.Key, ["filename"] = row.Filename, ["sizeBytes"] = row.SizeBytes }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        staged.Publish();
        await transaction.CommitAsync(cancellationToken);

        var uploader = (await owners.ResolveAsync(CompanyId, [userId], cancellationToken))[userId];
        return new AttachmentWrite.Attached(AttachmentViews.Of(row, projectId, testCase.Id, uploader));
    }

    private async Task<AttachmentWrite> RemoveAsync(
        Guid userId, Guid projectId, Guid caseId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } testCase)
        {
            return new AttachmentWrite.NotFound();
        }

        var row = await db.Set<AttachmentEntity>().OwnedById(AttachmentOwner.Case, testCase.Id, attachmentId).FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return new AttachmentWrite.NotFound();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Remove(row);
        // The filename is recorded here and nowhere else once the row and the bytes are gone: this line is the only surviving statement that the file existed.
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, "case.attachment.remove", AuditTarget, [testCase.Id],
            new JsonObject { ["key"] = testCase.Key, ["filename"] = row.Filename }.ToJsonString(), time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        store.Delete(row.StorageKey);
        await transaction.CommitAsync(cancellationToken);
        return new AttachmentWrite.Deleted();
    }
}
