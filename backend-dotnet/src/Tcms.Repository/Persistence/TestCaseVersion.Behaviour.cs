namespace Tcms.Repository.Persistence;

/// <summary>The Java <c>TestCaseVersion</c>: an immutable snapshot of the whole rendered case.</summary>
public sealed partial class TestCaseVersion
{
    public static TestCaseVersion Of(
        Guid id,
        Guid companyId,
        Guid caseId,
        int versionNo,
        string snapshot,
        string contentHash,
        string? changeComment,
        Guid authorId,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            CaseId = caseId,
            VersionNo = versionNo,
            Snapshot = snapshot,
            ContentHash = contentHash,
            ChangeComment = changeComment,
            Pinned = false,
            CreatedAt = now.UtcDateTime,
            CreatedBy = authorId,
        };
}
