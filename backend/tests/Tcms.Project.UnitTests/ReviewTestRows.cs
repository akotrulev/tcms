using Tcms.Project.Persistence;
using ParticipationEntity = Tcms.Project.Persistence.ReviewParticipation;
using ReviewEntity = Tcms.Project.Persistence.Review;

namespace Tcms.Project.UnitTests;

/// <summary>Review rows as the factories build them, with the fields a test does not care about filled in.</summary>
internal static class ReviewTestRows
{
    public static readonly DateTimeOffset At = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    public static ReviewEntity Open(Guid? submittedBy, int requiredPeerReviews = 0, ReviewSubjectType subjectType = ReviewSubjectType.Case) =>
        ReviewEntity.Open(TestIds.Next(), TestIds.Next(), TestIds.Next(), subjectType, TestIds.Next(), 1, requiredPeerReviews, submittedBy, At);

    public static ParticipationEntity Peer(ReviewEntity review, Guid userId, string verdict) =>
        ParticipationEntity.Of(TestIds.Next(), review.CompanyId, review.Id, userId, ReviewParticipationKinds.PeerReview, verdict, null, At);

    public static ParticipationEntity Approval(ReviewEntity review, Guid userId, string verdict) =>
        ParticipationEntity.Of(TestIds.Next(), review.CompanyId, review.Id, userId, ReviewParticipationKinds.Approval, verdict, null, At);
}
