namespace Tcms.Tracker.Persistence;

public sealed partial class IssueDependency
{
    /// <summary><paramref name="issueId"/> needs <paramref name="needsIssueId"/>. The caller has judged that it may.</summary>
    public static IssueDependency Create(
        Guid companyId, Guid issueId, Guid needsIssueId, Guid createdBy, DateTimeOffset now) =>
        new()
        {
            CompanyId = companyId,
            IssueId = issueId,
            NeedsIssueId = needsIssueId,
            CreatedAt = now.UtcDateTime,
            CreatedBy = createdBy,
        };
}
