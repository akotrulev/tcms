using Tcms.Http;
using Tcms.Http.Contract;
using CommentEntity = Tcms.Project.Persistence.ReviewComment;
using CommentView = Tcms.Http.Contract.ReviewComment;
using ParticipationView = Tcms.Http.Contract.ReviewParticipation;
using ReviewView = Tcms.Http.Contract.Review;

namespace Tcms.Project;

/// <summary>Reviews as the wire shows them — the Java <c>ReviewService.render</c> and <c>threads</c>.</summary>
internal static class ReviewRendering
{
    /// <summary>
    /// Each review in <paramref name="rows"/>' order, with its assignees, participations and comment threads. A person or team
    /// that no longer resolves renders as null rather than dropping the row it is on.
    /// </summary>
    public static IReadOnlyList<ReviewView> Render(
        ReviewRows rows, IReadOnlyDictionary<Guid, UserRef> people, IReadOnlyDictionary<Guid, TeamRef> teams)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var participations = rows.Participations.ToLookup(row => row.ReviewId);
        var comments = rows.Comments.ToLookup(row => row.ReviewId);
        var assignments = rows.Assignments.ToLookup(row => row.ReviewId);
        return rows.Reviews.Select(review => new ReviewView(
                approvedAt: InstantOf(review.ApprovedAt),
                approvedBy: PersonOf(people, review.ApprovedBy),
                assignees: assignments[review.Id].Select(row => new ReviewAssignee(
                    assignedAt: InstantOf(row.AssignedAt),
                    assignedBy: PersonOf(people, row.AssignedBy),
                    id: row.Id,
                    team: row.AssigneeTeamId is { } teamId ? teams.GetValueOrDefault(teamId) : null,
                    user: row.IsTeam ? null : PersonOf(people, row.AssigneeUserId))).ToList(),
                comments: Threads(comments[review.Id].ToList(), people),
                createdAt: InstantOf(review.CreatedAt),
                id: review.Id,
                participations: participations[review.Id].Select(row => new ParticipationView(
                    comment: row.Comment,
                    createdAt: InstantOf(row.CreatedAt),
                    id: row.Id,
                    kind: ContractEnum.Parse<ReviewParticipationKind>(row.Kind),
                    user: people.GetValueOrDefault(row.UserId),
                    verdict: ContractEnum.Parse<ReviewVerdict>(row.Verdict))).ToList(),
                state: ContractEnum.Parse<ReviewState>(review.State),
                subjectId: review.SubjectId,
                subjectType: ReviewSubjectTypes.ToContract(review.Subject),
                subjectVersionNo: review.SubjectVersionNo,
                submittedBy: PersonOf(people, review.CreatedBy)))
            .ToList();
    }

    /// <summary>
    /// A review's flat comments, oldest first, as roots with their replies in the order written. A reply whose root is not in
    /// the list surfaces as a root of its own rather than vanishing: a remark nothing renders is one nobody can answer.
    /// </summary>
    public static IReadOnlyList<CommentView> Threads(IReadOnlyList<CommentEntity> rows, IReadOnlyDictionary<Guid, UserRef> people)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var rootIds = rows.Where(row => row.IsRoot).Select(row => row.Id).ToHashSet();
        var replies = rows
            .Where(row => row.ParentId is { } parent && rootIds.Contains(parent))
            .ToLookup(row => row.ParentId.GetValueOrDefault(), row => ViewOf(row, people, []));
        return rows
            .Where(row => row.ParentId is not { } parent || !rootIds.Contains(parent))
            .Select(row => ViewOf(row, people, row.IsRoot ? replies[row.Id].ToList() : []))
            .ToList();
    }

    private static CommentView ViewOf(CommentEntity row, IReadOnlyDictionary<Guid, UserRef> people, IReadOnlyList<CommentView> replies) =>
        new(
            author: PersonOf(people, row.CreatedBy),
            body: row.Body,
            createdAt: InstantOf(row.CreatedAt),
            id: row.Id,
            replies: replies,
            resolvedAt: InstantOf(row.ResolvedAt),
            resolvedBy: PersonOf(people, row.ResolvedBy));

    private static UserRef? PersonOf(IReadOnlyDictionary<Guid, UserRef> people, Guid? id) =>
        id is { } present ? people.GetValueOrDefault(present) : null;

    private static DateTimeOffset InstantOf(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? InstantOf(DateTime? value) => value is { } present ? InstantOf(present) : null;
}
