using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>The writers of the Java <c>Release</c>. Each writer of a stored row moves <see cref="LockVersion"/> once.</summary>
public sealed partial class Release
{
    internal static Release Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        string version,
        string? description,
        DateOnly? targetDate,
        Guid userId,
        DateTimeOffset now)
    {
        var release = new Release
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Description = description,
            TargetDate = targetDate,
            Status = nameof(ReleaseStatus.PLANNED),
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = userId,
        };
        release.Rename(version);
        return release;
    }

    /// <summary>
    /// The one place <see cref="Version"/> and <see cref="SortKey"/> change, so <c>1.9</c> renamed to <c>1.10</c> moves in the list.
    /// Moves no version of its own: an edit ends in <see cref="Revise"/>.
    /// </summary>
    internal void Rename(string version)
    {
        SortKey = ReleaseSortKey.Of(version) ?? throw new ArgumentException("A release needs a version.", nameof(version));
        Version = version;
    }

    internal void Revise(string? description, DateOnly? targetDate, Guid userId, DateTimeOffset now)
    {
        Description = description;
        TargetDate = targetDate;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = userId;
        LockVersion++;
    }

    /// <summary>
    /// False, writing nothing, for a release already out: a second press is not a second shipment, so <see cref="ReleasedAt"/> is
    /// never restamped. Readiness does not gate it.
    /// </summary>
    internal bool Publish(Guid userId, DateTimeOffset now)
    {
        if (Status == nameof(ReleaseStatus.RELEASED))
        {
            return false;
        }

        Status = nameof(ReleaseStatus.RELEASED);
        ReleasedAt = now.UtcDateTime;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = userId;
        LockVersion++;
        return true;
    }
}
