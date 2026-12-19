namespace Tcms.Time;

/// <summary>An issue as an entry's subject, read from the tracker's projection by <see cref="IssueFacts"/>.</summary>
/// <param name="TypeLevel">The tracker's own word, <c>EPIC</c>, <c>STORY</c> or <c>TASK</c>.</param>
internal sealed record IssueSubject(
    Guid IssueId,
    string IssueKey,
    string Title,
    string TypeLevel,
    Guid ProjectId,
    string ProjectName,
    decimal? EstimateHours);
