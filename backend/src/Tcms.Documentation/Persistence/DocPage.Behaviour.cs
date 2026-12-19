using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Tcms.Documentation.Persistence;

/// <remarks>
/// <c>SearchVector</c> is never set: triggers on <c>doc_page</c> and <c>doc_block</c> maintain it. Every mutator a request performs
/// bumps <c>LockVersion</c> by hand, once per write.
/// </remarks>
public sealed partial class DocPage
{
    public const int MaxTitle = 200;

    private const int MaxSlugStem = 60;

    /// <summary>A new <c>DRAFT</c> page at version 1, under <paramref name="parent"/> or at the root of the space.</summary>
    public static DocPage Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid spaceId,
        DocPage? parent,
        string key,
        long keySeq,
        string title,
        Guid creatorId,
        string? idempotencyKey,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            SpaceId = spaceId,
            ParentId = parent?.Id,
            Key = key,
            KeySeq = keySeq,
            Path = PathUnder(parent, keySeq),
            Slug = Slugify(title, keySeq),
            Title = title,
            Status = DocPageStatuses.Draft,
            CurrentVersionNo = 1,
            CreatedAt = now.UtcDateTime,
            CreatedBy = creatorId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = creatorId,
            CreatedIdempotencyKey = idempotencyKey,
        };

    public void Retitle(string title, Guid editorId, DateTimeOffset now)
    {
        Title = title;
        Touch(editorId, now);
    }

    public void ApplyStatus(string status, Guid actorId, DateTimeOffset now)
    {
        Status = status;
        Touch(actorId, now);
    }

    /// <summary>Makes the page the document of one subject. Re-pointing is <see cref="UnlinkSubject"/> and then this.</summary>
    public void LinkTo(string subjectType, Guid subjectId, Guid actorId, DateTimeOffset now)
    {
        if (SubjectType is not null)
        {
            throw new InvalidOperationException($"Page {Key} already documents {SubjectType} {SubjectId}.");
        }

        SubjectType = subjectType;
        SubjectId = subjectId;
        Touch(actorId, now);
    }

    /// <summary>Releases the subject and keeps the page.</summary>
    public void UnlinkSubject(Guid actorId, DateTimeOffset now)
    {
        SubjectType = null;
        SubjectId = null;
        Touch(actorId, now);
    }

    public void SoftDelete(Guid actorId, DateTimeOffset now)
    {
        DeletedAt = now.UtcDateTime;
        Touch(actorId, now);
    }

    /// <summary>The next version number; it travels with the edit that made it, so it bumps no lock of its own.</summary>
    public int AdvanceVersion() => ++CurrentVersionNo;

    /// <summary>Labels come from the key number, never the title, so a retitle rewrites no path.</summary>
    private static LTree PathUnder(DocPage? parent, long keySeq) =>
        parent is null ? $"d{keySeq}" : $"{parent.Path}.d{keySeq}";

    private static string Slugify(string title, long keySeq)
    {
        var stem = NotSlug().Replace(title.ToLowerInvariant(), "-").Trim('-');
        if (stem.Length > MaxSlugStem)
        {
            stem = stem[..MaxSlugStem].TrimEnd('-');
        }

        return stem.Length == 0 ? $"page-{keySeq}" : $"{stem}-{keySeq}";
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();

    private void Touch(Guid actorId, DateTimeOffset now)
    {
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        LockVersion++;
    }
}
