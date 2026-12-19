namespace Tcms.Execution.Persistence;

public sealed partial class TestPlanVersion
{
    /// <summary>One saved version of a plan's execution-relevant content, unpinned.</summary>
    internal static TestPlanVersion Of(
        Guid id, Guid companyId, Guid planId, int versionNo, string snapshot, string contentHash, Guid authorId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            PlanId = planId,
            VersionNo = versionNo,
            Snapshot = snapshot,
            ContentHash = contentHash,
            Pinned = false,
            CreatedAt = now.UtcDateTime,
            CreatedBy = authorId,
        };
}
