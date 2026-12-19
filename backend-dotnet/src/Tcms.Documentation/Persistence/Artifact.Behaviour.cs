using Tcms.Documentation.Artifacts;

namespace Tcms.Documentation.Persistence;

/// <remarks>Every mutator bumps <c>LockVersion</c> by hand, once per write.</remarks>
public sealed partial class Artifact
{
    public const int MaxTitle = 200;
    public const int MaxCategory = 60;
    public const int MaxDescription = 2000;
    public const int MaxUrl = 2000;

    /// <summary>A new <c>ACTIVE</c> row. The kind's one target, its scope and its plan never change afterwards.</summary>
    internal static Artifact Register(
        Guid id,
        Guid companyId,
        Guid projectId,
        NewArtifact registration,
        Guid? attachmentId,
        Guid authorId,
        string? idempotencyKey,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Scope = registration.Scope,
            PlanId = registration.PlanId,
            Kind = registration.Kind,
            Category = registration.Category,
            Title = registration.Title,
            Description = registration.Description,
            DocPageId = registration.DocPageId,
            ExternalUrl = registration.ExternalUrl,
            ReportArtifactId = registration.ReportArtifactId,
            AttachmentId = attachmentId,
            WriteOnce = registration.WriteOnce,
            Status = ArtifactStatuses.Active,
            CreatedAt = now.UtcDateTime,
            CreatedBy = authorId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = authorId,
            CreatedIdempotencyKey = idempotencyKey,
        };

    public void SupersededBy(Guid replacementId, Guid actorId, DateTimeOffset now)
    {
        Status = ArtifactStatuses.Superseded;
        SupersededById = replacementId;
        Touch(actorId, now);
    }

    public void Amend(string title, string category, string? description, Guid actorId, DateTimeOffset now)
    {
        Title = title;
        Category = category;
        Description = description;
        Touch(actorId, now);
    }

    /// <summary>Takes the row out of circulation or puts it back. A replaced row is not a status anybody chooses.</summary>
    /// <exception cref="ArgumentException"><paramref name="target"/> is neither <c>ACTIVE</c> nor <c>ARCHIVED</c>.</exception>
    public void Circulate(string target, Guid actorId, DateTimeOffset now)
    {
        if (target is not (ArtifactStatuses.Active or ArtifactStatuses.Archived))
        {
            throw new ArgumentException(
                "SUPERSEDED is the outcome of registering a replacement, never a status to set.", nameof(target));
        }

        Status = target;
        Touch(actorId, now);
    }

    private void Touch(Guid actorId, DateTimeOffset now)
    {
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
