namespace Tcms.Tracker.Persistence;

/// <summary>The writer of the Java <c>IssueTransition</c>: one legal move. There is never a self-pair.</summary>
public sealed partial class IssueTransition
{
    internal static IssueTransition Allow(Guid companyId, Guid projectId, Guid fromStatusId, Guid toStatusId) =>
        new() { CompanyId = companyId, ProjectId = projectId, FromStatusId = fromStatusId, ToStatusId = toStatusId };
}
