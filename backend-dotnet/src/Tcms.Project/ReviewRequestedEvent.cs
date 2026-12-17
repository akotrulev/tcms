namespace Tcms.Project;

/// <summary>
/// <c>review.requested</c>'s payload — the Java <c>ReviewRequestedEvent</c>. Exactly one of the two assignee ids is set. The
/// member names are a wire format a consumer reads in its own type (plan 025 D36): <c>ReviewEventPayloadTests</c> pins them.
/// </summary>
internal sealed record ReviewRequestedEvent(
    Guid EventId,
    Guid ReviewId,
    Guid ProjectId,
    ReviewSubjectType SubjectType,
    Guid SubjectId,
    Guid? AssigneeUserId,
    Guid? AssigneeTeamId,
    Guid? RequestedBy)
{
    public const string Aggregate = "review";
}
