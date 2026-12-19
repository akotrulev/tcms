namespace Tcms.Project.Persistence;

/// <summary>
/// The Java <c>ReviewComment</c>'s factory and its one mutator. A comment is never edited or deleted — a remark is something
/// somebody said; only a thread root's resolution changes.
/// </summary>
public sealed partial class ReviewComment
{
    public bool IsRoot => ParentId is null;

    public bool IsResolved => ResolvedAt is not null;

    /// <param name="parentId">The thread root this replies to, or null for a root.</param>
    public static ReviewComment Of(
        Guid id, Guid companyId, Guid reviewId, Guid? parentId, string body, Guid? author, DateTimeOffset at) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ReviewId = reviewId,
            ParentId = parentId,
            Body = body,
            CreatedAt = at.UtcDateTime,
            CreatedBy = author,
        };

    /// <summary>Marks the thread dealt with, naming who and when, or re-opens it and clears both.</summary>
    public void Resolve(bool resolved, Guid? actor, DateTimeOffset at)
    {
        ResolvedAt = resolved ? at.UtcDateTime : null;
        ResolvedBy = resolved ? actor : null;
    }
}
