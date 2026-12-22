namespace Tcms.Tracker.Persistence;

/// <summary>The writers of a release area.</summary>
public sealed partial class ReleaseArea
{
    /// <summary>One area, or one part of it, unnamed: the cut's, owned by whoever it is carried over from, or one made later.</summary>
    internal static ReleaseArea Create(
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

    /// <summary>The owner and the name as they should now be; null clears one.</summary>
    internal void Describe(Guid? ownerId, string? name, Guid userId, DateTimeOffset now)
    {
        OwnerId = ownerId;
        Name = name;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = userId;
        LockVersion++;
    }

    /// <summary>The tester note on the part's pack as it should now be; null clears it.</summary>
    internal void Annotate(string? note, Guid userId, DateTimeOffset now)
    {
        Note = note;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = userId;
        LockVersion++;
    }

    /// <summary>
    /// Testing of the area or part is started once; a later start changes nothing. Part of the write it accompanies, so it
    /// bumps nothing of its own.
    /// </summary>
    internal void StartTesting(DateTimeOffset now) => TestingStartedAt ??= now.UtcDateTime;
}
