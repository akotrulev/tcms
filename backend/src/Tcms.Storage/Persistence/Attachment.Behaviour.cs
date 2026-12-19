namespace Tcms.Storage.Persistence;

/// <summary>
/// The Java <c>Attachment</c>'s factories: one per owner, so no call site ever spells an <c>owner_type</c>. Every
/// column is set here and none changes afterwards — an attachment is written once and deleted, never edited.
/// </summary>
public sealed partial class Attachment
{
    /// <summary>Evidence on a whole execution.</summary>
    public static Attachment ForExecution(
        Guid id, Guid companyId, Guid executionId, string storageKey, BlobUpload upload, Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, AttachmentOwner.Execution, executionId, storageKey, upload, userId, now);

    /// <summary>Evidence on one step result.</summary>
    public static Attachment ForStepResult(
        Guid id, Guid companyId, Guid stepResultId, string storageKey, BlobUpload upload, Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, AttachmentOwner.StepResult, stepResultId, storageKey, upload, userId, now);

    /// <summary>A file on a test case's definition.</summary>
    public static Attachment ForCase(
        Guid id, Guid companyId, Guid caseId, string storageKey, BlobUpload upload, Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, AttachmentOwner.Case, caseId, storageKey, upload, userId, now);

    /// <summary>A file embedded in a documentation page.</summary>
    public static Attachment ForDocPage(
        Guid id, Guid companyId, Guid pageId, string storageKey, BlobUpload upload, Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, AttachmentOwner.DocPage, pageId, storageKey, upload, userId, now);

    /// <summary>The bytes behind a <c>FILE</c> artifact.</summary>
    public static Attachment ForArtifact(
        Guid id, Guid companyId, Guid artifactId, string storageKey, BlobUpload upload, Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, AttachmentOwner.Artifact, artifactId, storageKey, upload, userId, now);

    /// <summary>
    /// A case clone's copy of <paramref name="source"/>: the source's company, name, type, size and checksum, under the
    /// new case and its own <paramref name="storageKey"/> — its own bytes, so deleting either leaves the other. The
    /// creator and the time are the clone's, not the original upload's.
    /// </summary>
    public static Attachment CopyForCase(Guid id, Attachment source, Guid caseId, string storageKey, Guid? userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Attachment
        {
            Id = id,
            CompanyId = source.CompanyId,
            OwnerType = AttachmentOwner.Case.ColumnValue(),
            OwnerId = caseId,
            StorageKey = storageKey,
            Filename = source.Filename,
            ContentType = source.ContentType,
            SizeBytes = source.SizeBytes,
            Checksum = source.Checksum,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
        };
    }

    private static Attachment Create(
        Guid id, Guid companyId, AttachmentOwner owner, Guid ownerId, string storageKey, BlobUpload upload, Guid? userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(upload);
        return new Attachment
        {
            Id = id,
            CompanyId = companyId,
            OwnerType = owner.ColumnValue(),
            OwnerId = ownerId,
            StorageKey = storageKey,
            Filename = upload.Filename,
            ContentType = upload.ContentType,
            SizeBytes = upload.SizeBytes,
            Checksum = upload.Checksum(),
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
        };
    }
}
