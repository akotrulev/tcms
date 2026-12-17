using Tcms.Http.Contract;
using ReviewEntity = Tcms.Project.Persistence.Review;

namespace Tcms.Project;

/// <summary>
/// A request to review, validated — the Java <c>ReviewAssigneeEdit</c>. Exactly one of a person and a team; a person must be
/// able to see the project (company membership is the wrong bar) and must not be the submitter, whose own review would not
/// count; a team must exist in the company.
/// </summary>
internal sealed record ReviewAssigneeEdit(Guid? UserId, Guid? TeamId)
{
    /// <param name="userReachesProject">Whether the named person can see the project — asked of the assignee, not the caller.</param>
    /// <param name="team">The named team, resolved in the company; null when none was named or it did not resolve.</param>
    public static Outcome Validate(ReviewAssignmentBody? request, ReviewEntity review, bool userReachesProject, TeamRef? team)
    {
        ArgumentNullException.ThrowIfNull(review);
        var errors = new FieldErrors();
        var userId = request?.UserId;
        var teamId = request?.TeamId;
        if (userId is null == teamId is null)
        {
            errors.Add("userId", "Ask either one person or one team to review, not both.");
        }
        else if (userId is not null)
        {
            if (!userReachesProject)
            {
                errors.Add("userId", "That person cannot see this project, so they cannot review it.");
            }
            else if (userId == review.CreatedBy)
            {
                errors.Add("userId", "They submitted this for review, so their own review would not count towards it.");
            }
        }
        else if (team is null)
        {
            errors.Add("teamId", "That team no longer exists.");
        }

        return errors.IsEmpty
            ? new Outcome.Valid(new ReviewAssigneeEdit(userId, teamId))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    internal abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        public sealed record Valid(ReviewAssigneeEdit Edit) : Outcome;
    }
}
