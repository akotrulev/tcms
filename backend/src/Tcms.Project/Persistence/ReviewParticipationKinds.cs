namespace Tcms.Project.Persistence;

/// <summary>
/// <c>review_participation.kind</c> as stored — the Java <c>ReviewParticipation.Kind</c>. Only an <see cref="Approval"/> row
/// moves a review's state, and only the ladder writes one. The wire enum is <see cref="Http.Contract.ReviewParticipationKind"/>.
/// </summary>
public static class ReviewParticipationKinds
{
    public const string PeerReview = "PEER_REVIEW";

    public const string Approval = "APPROVAL";
}
