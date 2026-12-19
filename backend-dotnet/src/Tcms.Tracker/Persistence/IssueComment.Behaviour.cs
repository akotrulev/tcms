namespace Tcms.Tracker.Persistence;

/// <summary>The writer of the Java <c>IssueComment</c>.</summary>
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
}
