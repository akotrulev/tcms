namespace Tcms.Project;

/// <summary>
/// <c>review.endorsed</c> and <c>review.changes_requested</c>'s payload — the Java <c>ReviewVerdictEvent</c>. It carries no
/// verdict: the event name is the verdict. The member names are a wire format (plan 025 D36).
/// </summary>
internal sealed record ReviewVerdictEvent(
    Guid EventId,
    Guid ReviewId,
    Guid ProjectId,
    ReviewSubjectType SubjectType,
    Guid SubjectId,
    Guid ReviewerId,
    Guid? SubmittedBy,
    string? Comment)
{
    public const string Aggregate = "review";
}
