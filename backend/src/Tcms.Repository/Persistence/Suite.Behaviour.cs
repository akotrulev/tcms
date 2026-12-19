namespace Tcms.Repository.Persistence;

/// <summary>
/// The Java <c>Suite</c>'s factory and mutators. A suite is flat since §98: a key, a name, a status and the composition
/// version its membership last took. <see cref="LockVersion"/> moves with every change, as the Java <c>@Version</c> did.
/// </summary>
public sealed partial class Suite
{
    public const string Draft = "DRAFT";

    /// <summary>A new suite: <c>DRAFT</c>, composition version 1 (the row's own v1 is written beside it).</summary>
    /// <param name="companyId">The open company, never a request value.</param>
    public static Suite Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        string key,
        long keySeq,
        string name,
        string? description,
        Guid? creatorId,
        string? idempotencyKey,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Key = key,
            KeySeq = keySeq,
            Name = name,
            Description = description,
            Position = 0,
            LifecycleStatus = Draft,
            CurrentVersionNo = 1,
            CreatedAt = now.UtcDateTime,
            CreatedBy = creatorId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = creatorId,
            CreatedIdempotencyKey = idempotencyKey,
        };

    /// <summary>The name and description only: a status an ordinary edit could set would be an approval anyone grants by saving.</summary>
    public void ApplyEdit(string name, string? description, Guid? editorId, DateTimeOffset now)
    {
        Name = name;
        Description = description;
        Touch(editorId, now);
    }

    public void ApplyStatus(string status, Guid? actorId, DateTimeOffset now)
    {
        LifecycleStatus = status;
        Touch(actorId, now);
    }

    /// <summary>
    /// Moves the composition version the suite's membership took. Declines to stamp an editor: a membership change is
    /// nobody's edit of this row.
    /// </summary>
    public void ApplyCompositionVersion(int versionNo)
    {
        CurrentVersionNo = versionNo;
        LockVersion++;
    }

    public void SoftDelete(Guid? actorId, DateTimeOffset now)
    {
        DeletedAt = now.UtcDateTime;
        Touch(actorId, now);
    }

    private void Touch(Guid? actorId, DateTimeOffset now)
    {
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        LockVersion++;
    }
}
