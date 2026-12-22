namespace Tcms.Tracker.Persistence;

/// <summary>The writers of a release area.</summary>
public sealed partial class ReleaseArea
{
    /// <summary>One area, or one part of it, as the cut makes it: unnamed, owned by whoever it is carried over from.</summary>
    internal static ReleaseArea AtCut(
        Guid id, Guid companyId, Guid releaseId, Guid? areaId, short part, Guid? ownerId, Guid userId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ReleaseId = releaseId,
            AreaId = areaId,
            Part = part,
            OwnerId = ownerId,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = userId,
        };
}
