namespace Tcms.Tracker.Persistence;

/// <summary>The writer of the Java <c>IssueLabelAssignment</c>.</summary>
public sealed partial class IssueLabelAssignment
{
    internal static IssueLabelAssignment Of(Guid companyId, Guid issueId, Guid labelId, DateTimeOffset now) =>
        new() { CompanyId = companyId, IssueId = issueId, LabelId = labelId, CreatedAt = now.UtcDateTime };
}
