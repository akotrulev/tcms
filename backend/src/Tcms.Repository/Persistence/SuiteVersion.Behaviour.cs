namespace Tcms.Repository.Persistence;

/// <summary>The Java <c>SuiteVersion.of</c>: one composition, stored with the digest that decides whether the next one is new.</summary>
public sealed partial class SuiteVersion
{
    /// <param name="companyId">The open company, never a request value.</param>
    public static SuiteVersion Of(
        Guid id, Guid companyId, Guid suiteId, int versionNo, string snapshot, string contentHash, Guid? authorId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            SuiteId = suiteId,
            VersionNo = versionNo,
            Snapshot = snapshot,
            ContentHash = contentHash,
            Pinned = false,
            CreatedAt = now.UtcDateTime,
            CreatedBy = authorId,
        };
}
