using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>The writers of the Java <c>Release</c>, which is a stack's and is born <c>OPEN</c>. Each writer of a stored row moves <see cref="LockVersion"/> once.</summary>
public sealed partial class Release
{
    internal static Release Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid stackId,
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
            StackId = stackId,
            Description = description,
            TargetDate = targetDate,
            Status = nameof(ReleaseStatus.OPEN),
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = userId,
        };
        release.Rename(version);
        return release;
    }

    /// <summary>
    /// A release an import brings in, already shipped in its source: <c>CLOSED</c>, cut and closed at the moment of the import
    /// (plan 036 §2). Nothing else makes a closed release until the cut and close transitions land.
    /// </summary>
    internal static Release ImportedClosed(
        Guid id, Guid companyId, Guid projectId, Guid stackId, string version, Guid userId, DateTimeOffset now)
    {
        var release = new Release
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            StackId = stackId,
            Status = nameof(ReleaseStatus.CLOSED),
            CutAt = now.UtcDateTime,
            ClosedAt = now.UtcDateTime,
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
}
