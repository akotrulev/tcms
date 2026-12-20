namespace Tcms.Storage.Persistence;

/// <summary>
/// The Java <c>Attachment</c>'s factories: one per owner, so no call site ever spells an <c>owner_type</c>. Every
/// column is set here, and the only change afterwards is a draft being claimed: <see cref="OwnerType"/> and
/// <see cref="OwnerId"/> move once, from the uploader to an issue or a comment. An attachment is otherwise written
/// once and deleted, never edited.
/// </summary>
public sealed partial class Attachment
{
    /// <summary>Evidence on a whole execution.</summary>
    public static Attachment ForExecution(
        Guid id, Guid companyId, Guid projectId, Guid executionId, string storageKey, BlobUpload upload, BlobFacts written,
        Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, projectId, AttachmentOwner.Execution, executionId, storageKey, upload, written, userId, now);

    /// <summary>Evidence on one step result.</summary>
    public static Attachment ForStepResult(
        Guid id, Guid companyId, Guid projectId, Guid stepResultId, string storageKey, BlobUpload upload, BlobFacts written,
        Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, projectId, AttachmentOwner.StepResult, stepResultId, storageKey, upload, written, userId, now);

    /// <summary>A file on a test case's definition.</summary>
    public static Attachment ForCase(
        Guid id, Guid companyId, Guid projectId, Guid caseId, string storageKey, BlobUpload upload, BlobFacts written,
        Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, projectId, AttachmentOwner.Case, caseId, storageKey, upload, written, userId, now);

    /// <summary>A file embedded in a documentation page.</summary>
    public static Attachment ForDocPage(
        Guid id, Guid companyId, Guid projectId, Guid pageId, string storageKey, BlobUpload upload, BlobFacts written,
        Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, projectId, AttachmentOwner.DocPage, pageId, storageKey, upload, written, userId, now);

    /// <summary>The bytes behind a <c>FILE</c> artifact.</summary>
    public static Attachment ForArtifact(
        Guid id, Guid companyId, Guid projectId, Guid artifactId, string storageKey, BlobUpload upload, BlobFacts written,
        Guid? userId, DateTimeOffset now) =>
        Create(id, companyId, projectId, AttachmentOwner.Artifact, artifactId, storageKey, upload, written, userId, now);

    /// <summary>A file uploaded into a project before anything names it: owned by its uploader until claimed.</summary>
    public static Attachment ForDraft(
        Guid id, Guid companyId, Guid projectId, string storageKey, BlobUpload upload, BlobFacts written,
        Guid userId, DateTimeOffset now) =>
        Create(id, companyId, projectId, AttachmentOwner.Draft, userId, storageKey, upload, written, userId, now);

    /// <summary>
    /// A case clone's copy of <paramref name="source"/>: the source's company, project, name, type, size and checksum, under the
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
            ProjectId = source.ProjectId,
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

    /// <summary>The draft becomes a file of the issue. Whose draft it is, and in which project, is the caller's check.</summary>
    /// <exception cref="InvalidOperationException">It is not a draft.</exception>
    public void ClaimForIssue(Guid issueId) => Claim(AttachmentOwner.Issue, issueId);

    /// <summary>The draft becomes a file of the comment, under the same terms as <see cref="ClaimForIssue"/>.</summary>
    /// <exception cref="InvalidOperationException">It is not a draft.</exception>
    public void ClaimForComment(Guid commentId) => Claim(AttachmentOwner.IssueComment, commentId);

    private void Claim(AttachmentOwner owner, Guid ownerId)
    {
        if (OwnerType != AttachmentOwner.Draft.ColumnValue())
        {
            throw new InvalidOperationException($"Only a draft can be claimed: attachment {Id:D} belongs to {OwnerType}.");
        }

        OwnerType = owner.ColumnValue();
        OwnerId = ownerId;
    }

    private static Attachment Create(
        Guid id, Guid companyId, Guid projectId, AttachmentOwner owner, Guid ownerId, string storageKey, BlobUpload upload, BlobFacts written,
        Guid? userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(upload);
        ArgumentNullException.ThrowIfNull(written);
        return new Attachment
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            OwnerType = owner.ColumnValue(),
            OwnerId = ownerId,
            StorageKey = storageKey,
            Filename = upload.Filename,
            ContentType = upload.ContentType,
            SizeBytes = written.SizeBytes,
            Checksum = written.Checksum,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
        };
    }
}
