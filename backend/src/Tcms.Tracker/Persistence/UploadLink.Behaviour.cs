namespace Tcms.Tracker.Persistence;

/// <summary>A one-time upload link: issued with its lifetime, spent by the conditional write in <c>UploadLinkService</c>.</summary>
public sealed partial class UploadLink
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    internal static UploadLink Issue(
        Guid id, Guid companyId, Guid projectId, Guid issueId, Guid userId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            IssueId = issueId,
            CreatedBy = userId,
            CreatedAt = now.UtcDateTime,
            ExpiresAt = now.UtcDateTime + Lifetime,
        };

    /// <summary>A link tied to no issue (plan 045): its draft is claimed by whatever the caller then names it in.</summary>
    internal static UploadLink ForProject(Guid id, Guid companyId, Guid projectId, Guid userId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            CreatedBy = userId,
            CreatedAt = now.UtcDateTime,
            ExpiresAt = now.UtcDateTime + Lifetime,
        };

    /// <summary>Unspent and not yet expired; the instant it expires is already too late.</summary>
    internal bool TakesAFileAt(DateTimeOffset now) => UsedAt is null && now.UtcDateTime < ExpiresAt;
}
