namespace Tcms.Tracker.Persistence;

/// <summary>The writers of an issue's comment.</summary>
public sealed partial class IssueComment
{
    internal static IssueComment Write(Guid id, Guid companyId, Guid issueId, string body, Guid authorId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            IssueId = issueId,
            Body = body,
            CreatedAt = now.UtcDateTime,
            CreatedBy = authorId,
        };

    /// <summary>Replaces the text whole; no earlier version is kept.</summary>
    internal void Edit(string body, DateTimeOffset now)
    {
        Body = body;
        EditedAt = now.UtcDateTime;
    }

    /// <summary>
    /// A comment brought from another tracker: its author's account when one matched, else the source's own name for them,
    /// never both.
    /// </summary>
    internal static IssueComment Imported(
        Guid id, Guid companyId, Guid issueId, string body, Guid? authorId, string externalAuthor, DateTimeOffset createdAt) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            IssueId = issueId,
            Body = body,
            CreatedAt = createdAt.UtcDateTime,
            CreatedBy = authorId,
            ExternalAuthor = authorId is null ? externalAuthor : null,
        };
}
