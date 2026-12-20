namespace Tcms.Project;

/// <summary>
/// <c>review.approved</c>'s payload — the Java <c>ReviewApprovedEvent</c>: the sign-off, naming the version that was read.
/// The member names are a wire format (plan 025 D36).
/// </summary>
internal sealed record ReviewApprovedEvent(
    Guid EventId,
    Guid ReviewId,
    Guid ProjectId,
    ReviewSubjectType SubjectType,
    Guid SubjectId,
    int SubjectVersionNo,
    Guid? ApprovedBy,
    Guid? SubmittedBy)
{
    public const string Aggregate = "review";
}
