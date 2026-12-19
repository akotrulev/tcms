using Tcms.Project.Persistence;
using AssignmentEntity = Tcms.Project.Persistence.ReviewAssignment;
using CommentEntity = Tcms.Project.Persistence.ReviewComment;

namespace Tcms.Project.UnitTests;

/// <summary>The review entities' factories and mutators: what opens, ends and resolves.</summary>
[TestFixture]
public sealed class ReviewBehaviourTests
{
    private static readonly Guid Submitter = TestIds.Next();

    [Test]
    public void Should_OpenInReviewPinnedToTheVersionAndMinimum_When_ASubjectIsSubmitted()
    {
        var review = ReviewTestRows.Open(Submitter, 2, ReviewSubjectType.Suite);

        Assert.Multiple(() =>
        {
            Assert.That(review.IsOpen, Is.True);
            Assert.That(review.SubjectType, Is.EqualTo("SUITE"));
            Assert.That(review.Subject, Is.EqualTo(ReviewSubjectType.Suite));
            Assert.That(review.RequiredPeerReviews, Is.EqualTo(2));
            Assert.That(review.CreatedBy, Is.EqualTo(Submitter));
            Assert.That(review.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc), "Npgsql writes a timestamptz only from UTC");
        });
    }

    [Test]
    public void Should_NameTheSignerAndBumpTheVersion_When_Approved()
    {
        var review = ReviewTestRows.Open(Submitter);
        var signer = TestIds.Next();

        review.Approve(signer, ReviewTestRows.At);

        Assert.Multiple(() =>
        {
            Assert.That(review.State, Is.EqualTo(ReviewStates.Approved));
            Assert.That(review.ApprovedBy, Is.EqualTo(signer));
            Assert.That(review.IsOpen, Is.False);
            Assert.That(review.LockVersion, Is.EqualTo(1));
        });
    }

    [TestCase(true, ReviewStates.Withdrawn)]
    [TestCase(false, ReviewStates.Rejected)]
    public void Should_EndWithoutASignOff_When_Closed(bool withdrawn, string expected)
    {
        var review = ReviewTestRows.Open(Submitter);

        review.Close(withdrawn);

        Assert.Multiple(() =>
        {
            Assert.That(review.State, Is.EqualTo(expected));
            Assert.That(review.ApprovedBy, Is.Null);
        });
    }

    [Test]
    public void Should_StampAndClearWhoResolved_When_AThreadIsResolvedAndReopened()
    {
        var resolver = TestIds.Next();
        var comment = CommentEntity.Of(TestIds.Next(), TestIds.Next(), TestIds.Next(), null, "Root", Submitter, ReviewTestRows.At);

        comment.Resolve(true, resolver, ReviewTestRows.At);
        var resolved = (comment.IsResolved, comment.ResolvedBy);
        comment.Resolve(false, resolver, ReviewTestRows.At);

        Assert.Multiple(() =>
        {
            Assert.That(resolved, Is.EqualTo((true, (Guid?)resolver)));
            Assert.That((comment.IsResolved, comment.ResolvedBy), Is.EqualTo((false, (Guid?)null)));
            Assert.That(comment.IsRoot, Is.True);
        });
    }

    [Test]
    public void Should_SetExactlyOneAssignee_When_APersonOrATeamIsAsked()
    {
        var person = AssignmentEntity.OfUser(TestIds.Next(), TestIds.Next(), TestIds.Next(), Submitter, null, ReviewTestRows.At);
        var team = AssignmentEntity.OfTeam(TestIds.Next(), TestIds.Next(), TestIds.Next(), TestIds.Next(), null, ReviewTestRows.At);

        Assert.Multiple(() =>
        {
            Assert.That((person.IsTeam, person.AssigneeUserId, person.AssigneeTeamId is null), Is.EqualTo((false, (Guid?)Submitter, true)));
            Assert.That((team.IsTeam, team.AssigneeUserId), Is.EqualTo((true, (Guid?)null)));
        });
    }
}
