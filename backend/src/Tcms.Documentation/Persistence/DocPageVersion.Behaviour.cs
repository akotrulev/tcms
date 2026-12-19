namespace Tcms.Documentation.Persistence;

public sealed partial class DocPageVersion
{
    public static DocPageVersion Of(
        Guid id, Guid companyId, Guid pageId, int versionNo, string snapshot, string contentHash, Guid authorId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            PageId = pageId,
            VersionNo = versionNo,
            Snapshot = snapshot,
            ContentHash = contentHash,
            Pinned = false,
            CreatedAt = now.UtcDateTime,
            CreatedBy = authorId,
        };
}
