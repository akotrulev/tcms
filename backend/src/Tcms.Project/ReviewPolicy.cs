using Tcms.Project.Persistence;
using ParticipationEntity = Tcms.Project.Persistence.ReviewParticipation;
using ReviewEntity = Tcms.Project.Persistence.Review;

namespace Tcms.Project;

/// <summary>
/// §6g's rules over rows already read — the decisions inside the Java <c>ReviewService</c>, kept free of the database so each
/// can be stated and tested on its own.
/// </summary>
internal static class ReviewPolicy
{
    /// <summary>
    /// What a ladder's move into <paramref name="to"/> writes. Into review opens one — unless one is open (re-stamping its
    /// version would move a reviewer onto content they never saw) or the project opted out. Out of review closes the open one:
    /// approved, withdrawn by its submitter, or rejected by anybody else. With no open review nothing is written, because an
    /// artifact approved before reviews were recorded has none, and inventing one would fabricate a review nobody held.
    /// </summary>
    /// <param name="actorId">The authenticated caller; a null actor is never the submitter, so its move is a rejection.</param>
    public static ReviewMove Decide(ReviewStanding to, ReviewEntity? open, bool reviewEnabled, Guid? actorId)
    {
        if (to == ReviewStanding.InReview)
        {
            return open is null && reviewEnabled ? ReviewMove.Open : ReviewMove.Nothing;
        }

        if (open is null)
        {
            return ReviewMove.Nothing;
        }

        if (to == ReviewStanding.Approved)
        {
            return ReviewMove.Approve;
        }

        return actorId is not null && actorId == open.CreatedBy ? ReviewMove.Withdraw : ReviewMove.Reject;
    }

    /// <summary>
    /// The open reviews among <paramref name="open"/> whose approval by <paramref name="actorId"/> the policy refuses, keyed by
    /// subject, with the sentence to refuse with. Two rules: the submitter may not approve their own work unless the project
    /// allows it (an unattributable review does not bind it, or nobody could ever approve it), and the peer minimum pinned on
    /// the review must be met.
    /// </summary>
    /// <param name="participations">Every participation of those reviews, oldest first.</param>
    public static IReadOnlyDictionary<Guid, string> Refusals(
        ReviewSubjectType subjectType,
        IReadOnlyCollection<ReviewEntity> open,
        IEnumerable<ParticipationEntity> participations,
        ReviewSettings policy,
        Guid? actorId)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(policy);
        var lgtms = StandingLgtms(open, participations);
        var noun = ReviewSubjectTypes.NounOf(subjectType);
        var refused = new Dictionary<Guid, string>();
        foreach (var review in open)
        {
            if (!policy.AuthorMayApproveOwnWork && review.CreatedBy is not null && review.CreatedBy == actorId)
            {
                refused[review.SubjectId] =
                    $"You submitted this {noun} for review, and this project asks somebody else to approve it.";
                continue;
            }

            var required = review.RequiredPeerReviews;
            var held = lgtms.GetValueOrDefault(review.Id);
            if (required > 0 && held < required)
            {
                refused[review.SubjectId] =
                    $"This {noun} needs {required} peer {(required == 1 ? "review" : "reviews")} before it can be approved, and has {held}.";
            }
        }

        return refused;
    }

    /// <summary>
    /// How many distinct people other than the submitter stand behind each review: a person counts when their latest peer
    /// verdict is LGTM, so somebody who said LGTM and then asked for changes does not. Approval rows are the sign-off, not
    /// advice, and the submitter's own LGTM is not a second opinion.
    /// </summary>
    /// <param name="participations">Oldest first: the last verdict a person gave wins.</param>
    public static IReadOnlyDictionary<Guid, int> StandingLgtms(
        IEnumerable<ReviewEntity> reviews, IEnumerable<ParticipationEntity> participations)
    {
        var submitters = reviews.ToDictionary(review => review.Id, review => review.CreatedBy);
        var latest = new Dictionary<Guid, Dictionary<Guid, string>>();
        foreach (var row in participations)
        {
            if (row.Kind != ReviewParticipationKinds.PeerReview
                || !submitters.TryGetValue(row.ReviewId, out var submitter)
                || row.UserId == submitter)
            {
                continue;
            }

            if (!latest.TryGetValue(row.ReviewId, out var byUser))
            {
                byUser = [];
                latest[row.ReviewId] = byUser;
            }

            byUser[row.UserId] = row.Verdict;
        }

        return latest.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.Values.Count(verdict => verdict == ReviewVerdicts.Lgtm));
    }

    /// <summary>
    /// A peer's verdict, trimmed and without case: only <c>LGTM</c> and <c>CHANGES_REQUESTED</c>. The two binding verdicts
    /// are refused like any other word, because approving is the ladder's act, gated on <c>*:approve</c>.
    /// </summary>
    public static string? PeerVerdictOf(string? value) =>
        value?.Trim().ToUpperInvariant() switch
        {
            ReviewVerdicts.Lgtm => ReviewVerdicts.Lgtm,
            ReviewVerdicts.ChangesRequested => ReviewVerdicts.ChangesRequested,
            _ => null,
        };

    /// <summary>The event a peer verdict records: its name carries the verdict, so a subscriber never filters.</summary>
    /// <exception cref="InvalidOperationException">A binding verdict: <see cref="PeerVerdictOf"/> refuses those.</exception>
    public static string EventTypeOf(string peerVerdict) => peerVerdict switch
    {
        ReviewVerdicts.Lgtm => Tenancy.OutboxEvents.ReviewEndorsed,
        ReviewVerdicts.ChangesRequested => Tenancy.OutboxEvents.ReviewChangesRequested,
        _ => throw new InvalidOperationException($"'{peerVerdict}' is not a peer verdict."),
    };

    /// <summary>The one spelling of "this review has ended", given by all five writes, naming the one way forward.</summary>
    public static string ClosedMessage(ReviewSubjectType subjectType) =>
        $"This review has already ended. Submit the {ReviewSubjectTypes.NounOf(subjectType)} for review again to reopen it.";

    /// <summary>A blank remark is no remark: trimmed, or null.</summary>
    public static string? RemarkOf(string? comment) =>
        string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
}
