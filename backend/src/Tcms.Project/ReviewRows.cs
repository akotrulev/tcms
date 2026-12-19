using AssignmentEntity = Tcms.Project.Persistence.ReviewAssignment;
using CommentEntity = Tcms.Project.Persistence.ReviewComment;
using ParticipationEntity = Tcms.Project.Persistence.ReviewParticipation;
using ReviewEntity = Tcms.Project.Persistence.Review;

namespace Tcms.Project;

/// <summary>
/// Reviews and everything rendered under them, each list oldest first — what <see cref="ReviewRendering"/> turns into the
/// wire shape once the people and teams named in it are resolved.
/// </summary>
internal sealed record ReviewRows(
    IReadOnlyList<ReviewEntity> Reviews,
    IReadOnlyList<ParticipationEntity> Participations,
    IReadOnlyList<CommentEntity> Comments,
    IReadOnlyList<AssignmentEntity> Assignments)
{
    /// <summary>
    /// Every person the rows name — submitters, approvers, participants, commenters, resolvers, the people asked and those who
    /// asked them — so one directory call resolves them all.
    /// </summary>
    public IReadOnlyCollection<Guid> PeopleIds()
    {
        var ids = new HashSet<Guid>();
        foreach (var review in Reviews)
        {
            AddIfPresent(ids, review.CreatedBy);
            AddIfPresent(ids, review.ApprovedBy);
        }

        foreach (var row in Participations)
        {
            ids.Add(row.UserId);
        }

        foreach (var row in Comments)
        {
            AddIfPresent(ids, row.CreatedBy);
            AddIfPresent(ids, row.ResolvedBy);
        }

        foreach (var row in Assignments)
        {
            AddIfPresent(ids, row.AssigneeUserId);
            AddIfPresent(ids, row.AssignedBy);
        }

        return ids;
    }

    /// <summary>Every team asked; usually none.</summary>
    public IReadOnlyCollection<Guid> TeamIds() =>
        Assignments.Select(row => row.AssigneeTeamId).OfType<Guid>().ToHashSet();

    private static void AddIfPresent(HashSet<Guid> ids, Guid? id)
    {
        if (id is { } present)
        {
            ids.Add(present);
        }
    }
}
