namespace Tcms.Tracker.Persistence;

/// <summary>The writers of <see cref="Stack"/>. Each writer of a stored row moves <see cref="LockVersion"/> once.</summary>
public sealed partial class Stack
{
    internal static Stack Create(
        Guid id, Guid companyId, Guid projectId, string name, int position, Guid userId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Name = name,
            Position = position,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = userId,
        };

    internal void Edit(string name, string? testProcedure, Guid userId, DateTimeOffset now)
    {
        Name = name;
        TestProcedure = testProcedure;
        Touch(userId, now);
    }

    internal void MoveTo(int position, Guid userId, DateTimeOffset now)
    {
        Position = position;
        Touch(userId, now);
    }

    /// <summary>An archived stack keeps its position; <see cref="Unarchive"/> gives it a new one.</summary>
    internal void Archive(Guid userId, DateTimeOffset now)
    {
        ArchivedAt = now.UtcDateTime;
        Touch(userId, now);
    }

    internal void Unarchive(int position, Guid userId, DateTimeOffset now)
    {
        ArchivedAt = null;
        Position = position;
        Touch(userId, now);
    }

    private void Touch(Guid userId, DateTimeOffset now)
    {
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = userId;
        LockVersion++;
    }
}
