using Tcms.Project.Persistence;
using Tcms.Tenancy;

namespace Tcms.Project.UnitTests;

/// <summary>§6g's rules over rows already read: what a ladder move writes, which approvals are refused, who stands behind a review.</summary>
[TestFixture]
public sealed class ReviewPolicyTests
{
    private static readonly Guid Submitter = TestIds.Next();
    private static readonly Guid Peer = TestIds.Next();
    private static readonly Guid OtherPeer = TestIds.Next();

    private static ReviewSettings Policy(bool authorMayApprove) =>
        ProjectSettings.Defaults with { AuthorMayApproveOwnWork = authorMayApprove };

    [TestCase(true, nameof(ReviewMove.Open))]
    [TestCase(false, nameof(ReviewMove.Nothing))]
    public void Should_OpenOnlyWhereTheProjectReviews_When_NoReviewIsOpenAndTheArtifactIsSubmitted(bool reviewEnabled, string expected) =>
        Assert.That(ReviewPolicy.Decide(ReviewStanding.InReview, null, reviewEnabled, Submitter).ToString(), Is.EqualTo(expected));

    [Test]
    public void Should_LeaveTheOpenReviewAsItIs_When_TheArtifactIsSubmittedAgain() =>
        Assert.That(ReviewPolicy.Decide(ReviewStanding.InReview, ReviewTestRows.Open(Submitter), true, Submitter), Is.EqualTo(ReviewMove.Nothing));

    [TestCase(ReviewStanding.Approved)]
    [TestCase(ReviewStanding.OutsideReview)]
    public void Should_WriteNothing_When_NoReviewIsOpen(ReviewStanding to) =>
        Assert.That(ReviewPolicy.Decide(to, null, true, Submitter), Is.EqualTo(ReviewMove.Nothing));

    [Test]
    public void Should_Approve_When_AnOpenReviewsArtifactIsApproved() =>
        Assert.That(ReviewPolicy.Decide(ReviewStanding.Approved, ReviewTestRows.Open(Submitter), false, Peer), Is.EqualTo(ReviewMove.Approve));

    [Test]
    public void Should_Withdraw_When_TheSubmitterTakesItBack() =>
        Assert.That(ReviewPolicy.Decide(ReviewStanding.OutsideReview, ReviewTestRows.Open(Submitter), true, Submitter), Is.EqualTo(ReviewMove.Withdraw));

    [Test]
    public void Should_Reject_When_SomebodyElseSendsItBack() =>
        Assert.That(ReviewPolicy.Decide(ReviewStanding.OutsideReview, ReviewTestRows.Open(Submitter), true, Peer), Is.EqualTo(ReviewMove.Reject));

    [Test]
    public void Should_Reject_When_TheReviewIsUnattributable() =>
        Assert.That(ReviewPolicy.Decide(ReviewStanding.OutsideReview, ReviewTestRows.Open(null), true, Peer), Is.EqualTo(ReviewMove.Reject));

    [Test]
    public void Should_RefuseTheSubmitterInTheSubjectsWords_When_TheProjectAsksSomebodyElseToApprove()
    {
        var review = ReviewTestRows.Open(Submitter, subjectType: ReviewSubjectType.Plan);

        var refused = ReviewPolicy.Refusals(ReviewSubjectType.Plan, [review], [], Policy(false), Submitter);

        Assert.That(refused[review.SubjectId], Is.EqualTo("You submitted this plan for review, and this project asks somebody else to approve it."));
    }

    [Test]
    public void Should_LetTheSubmitterApprove_When_TheProjectAllowsIt() =>
        Assert.That(ReviewPolicy.Refusals(ReviewSubjectType.Case, [ReviewTestRows.Open(Submitter)], [], Policy(true), Submitter), Is.Empty);

    [Test]
    public void Should_LetAnybodyApprove_When_TheReviewIsUnattributable() =>
        Assert.That(ReviewPolicy.Refusals(ReviewSubjectType.Case, [ReviewTestRows.Open(null)], [], Policy(false), Peer), Is.Empty);

    [TestCase(1, "This case needs 1 peer review before it can be approved, and has 0.")]
    [TestCase(2, "This case needs 2 peer reviews before it can be approved, and has 0.")]
    public void Should_RefuseWithTheCount_When_ThePinnedPeerMinimumIsNotMet(int required, string expected)
    {
        var review = ReviewTestRows.Open(Submitter, required);

        var refused = ReviewPolicy.Refusals(ReviewSubjectType.Case, [review], [], Policy(true), Peer);

        Assert.That(refused[review.SubjectId], Is.EqualTo(expected));
    }

    [Test]
    public void Should_LetItThrough_When_EnoughPeersStandBehindIt()
    {
        var review = ReviewTestRows.Open(Submitter, 2);

        var refused = ReviewPolicy.Refusals(
            ReviewSubjectType.Case,
            [review],
            [ReviewTestRows.Peer(review, Peer, ReviewVerdicts.Lgtm), ReviewTestRows.Peer(review, OtherPeer, ReviewVerdicts.Lgtm)],
            Policy(true),
            Peer);

        Assert.That(refused, Is.Empty);
    }

    [Test]
    public void Should_CountOnlyTheLatestVerdictOfEachPeerOtherThanTheSubmitter_When_TheTrailHasRelented()
    {
        var review = ReviewTestRows.Open(Submitter);
        var unrelated = ReviewTestRows.Open(Submitter);

        var standing = ReviewPolicy.StandingLgtms(
            [review],
            [
                ReviewTestRows.Peer(review, Peer, ReviewVerdicts.Lgtm),
                ReviewTestRows.Peer(review, Peer, ReviewVerdicts.ChangesRequested),
                ReviewTestRows.Peer(review, OtherPeer, ReviewVerdicts.ChangesRequested),
                ReviewTestRows.Peer(review, OtherPeer, ReviewVerdicts.Lgtm),
                ReviewTestRows.Peer(review, Submitter, ReviewVerdicts.Lgtm),
                ReviewTestRows.Approval(review, Peer, ReviewVerdicts.Approved),
                ReviewTestRows.Peer(unrelated, Peer, ReviewVerdicts.Lgtm),
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(standing[review.Id], Is.EqualTo(1), "Peer relented to changes; OtherPeer relented to LGTM; the submitter does not count");
            Assert.That(standing.ContainsKey(unrelated.Id), Is.False, "only the reviews asked about");
        });
    }

    [TestCase("LGTM", ExpectedResult = "LGTM")]
    [TestCase(" lgtm ", ExpectedResult = "LGTM")]
    [TestCase("changes_requested", ExpectedResult = "CHANGES_REQUESTED")]
    [TestCase("APPROVED", ExpectedResult = null)]
    [TestCase("REJECTED", ExpectedResult = null)]
    [TestCase("", ExpectedResult = null)]
    [TestCase(null, ExpectedResult = null)]
    public string? Should_AcceptOnlyTheTwoAdvisoryVerdicts_When_APeerVerdictIsParsed(string? sent) => ReviewPolicy.PeerVerdictOf(sent);

    [TestCase(ReviewVerdicts.Lgtm, ExpectedResult = OutboxEvents.ReviewEndorsed)]
    [TestCase(ReviewVerdicts.ChangesRequested, ExpectedResult = OutboxEvents.ReviewChangesRequested)]
    public string Should_NameTheEventAfterTheVerdict_When_APeerVerdictIsRecorded(string verdict) => ReviewPolicy.EventTypeOf(verdict);

    [Test]
    public void Should_Throw_When_ABindingVerdictReachesThePeerEvent() =>
        Assert.Throws<InvalidOperationException>(() => ReviewPolicy.EventTypeOf(ReviewVerdicts.Approved));

    [Test]
    public void Should_NameTheWayForward_When_AReviewHasEnded() =>
        Assert.That(
            ReviewPolicy.ClosedMessage(ReviewSubjectType.Suite),
            Is.EqualTo("This review has already ended. Submit the suite for review again to reopen it."));

    [TestCase("  Looks right ", ExpectedResult = "Looks right")]
    [TestCase("   ", ExpectedResult = null)]
    [TestCase(null, ExpectedResult = null)]
    public string? Should_TrimARemarkOrDropABlankOne_When_ARemarkIsSent(string? sent) => ReviewPolicy.RemarkOf(sent);
}
