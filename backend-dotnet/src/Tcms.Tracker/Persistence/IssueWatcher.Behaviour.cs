namespace Tcms.Tracker.Persistence;

/// <summary>The writer of the Java <c>IssueWatcher</c>.</summary>
public sealed partial class IssueWatcher
{
    internal static IssueWatcher Follow(Guid companyId, Guid issueId, Guid userId, DateTimeOffset now) =>
        new() { CompanyId = companyId, IssueId = issueId, UserId = userId, CreatedAt = now.UtcDateTime };
}
