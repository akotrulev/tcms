namespace Tcms.Time.Persistence;

/// <summary>The Java <c>IssueTimeRollup</c>'s factory and its one mutator. One writer: <c>RollupService</c>.</summary>
public sealed partial class IssueTimeRollup
{
    internal static IssueTimeRollup Of(Guid issueId, Guid companyId) => new() { IssueId = issueId, CompanyId = companyId };

    /// <summary>Both figures replaced, never adjusted by a delta.</summary>
    internal void Restate(Guid projectId, decimal approved, decimal pending, DateTimeOffset now)
    {
        ProjectId = projectId;
        ApprovedHours = approved;
        PendingHours = pending;
        UpdatedAt = now.UtcDateTime;
    }
}
