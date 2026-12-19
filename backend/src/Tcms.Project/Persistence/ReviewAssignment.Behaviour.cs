namespace Tcms.Project.Persistence;

/// <summary>
/// The Java <c>ReviewAssignment</c>'s factories: one person or one team asked to review, never both
/// (<c>ck_review_assignment_one_assignee</c>). A worklist entry, so withdrawing one deletes it.
/// </summary>
public sealed partial class ReviewAssignment
{
    public bool IsTeam => AssigneeTeamId is not null;

    public static ReviewAssignment OfUser(
        Guid id, Guid companyId, Guid reviewId, Guid userId, Guid? assignedBy, DateTimeOffset at) =>
        Of(id, companyId, reviewId, userId, null, assignedBy, at);

    public static ReviewAssignment OfTeam(
        Guid id, Guid companyId, Guid reviewId, Guid teamId, Guid? assignedBy, DateTimeOffset at) =>
        Of(id, companyId, reviewId, null, teamId, assignedBy, at);

    private static ReviewAssignment Of(
        Guid id, Guid companyId, Guid reviewId, Guid? userId, Guid? teamId, Guid? assignedBy, DateTimeOffset at) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ReviewId = reviewId,
            AssigneeUserId = userId,
            AssigneeTeamId = teamId,
            AssignedBy = assignedBy,
            AssignedAt = at.UtcDateTime,
        };
}
