using CommentEntity = Tcms.Project.Persistence.ReviewComment;

namespace Tcms.Project.UnitTests;

/// <summary>A review comment's validation: a body, under the ceiling, and a reply only to a root of the same review.</summary>
[TestFixture]
public sealed class ReviewCommentEditTests
{
    private static CommentEntity Root() =>
        CommentEntity.Of(TestIds.Next(), TestIds.Next(), TestIds.Next(), null, "Root", TestIds.Next(), ReviewTestRows.At);

    private static IReadOnlyCollection<string> FieldsOf(ReviewCommentEdit.Outcome outcome) =>
        outcome is ReviewCommentEdit.Outcome.Invalid invalid ? [.. invalid.Errors.Keys] : [];

    [Test]
    public void Should_TrimTheBody_When_ARootIsWritten()
    {
        var outcome = ReviewCommentEdit.Validate(new ReviewCommentBody("  Is the migration suite in scope?  ", null), null);

        Assert.That(outcome, Is.EqualTo(new ReviewCommentEdit.Outcome.Valid(new ReviewCommentEdit("Is the migration suite in scope?", null))));
    }

    [Test]
    public void Should_KeepTheParent_When_TheReplyIsToARoot()
    {
        var root = Root();

        var outcome = ReviewCommentEdit.Validate(new ReviewCommentBody("It is", root.Id), root);

        Assert.That(outcome, Is.EqualTo(new ReviewCommentEdit.Outcome.Valid(new ReviewCommentEdit("It is", root.Id))));
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void Should_RefuseTheBody_When_ItIsBlank(string? body) =>
        Assert.That(FieldsOf(ReviewCommentEdit.Validate(new ReviewCommentBody(body, null), null)), Is.EqualTo(new[] { "body" }));

    [Test]
    public void Should_RefuseTheBody_When_NoBodyWasSent() =>
        Assert.That(FieldsOf(ReviewCommentEdit.Validate(null, null)), Is.EqualTo(new[] { "body" }));

    [Test]
    public void Should_RefuseTheBody_When_ItIsOverTheCeiling() =>
        Assert.That(
            FieldsOf(ReviewCommentEdit.Validate(new ReviewCommentBody(new string('x', ReviewCommentEdit.MaxBody + 1), null), null)),
            Is.EqualTo(new[] { "body" }));

    [Test]
    public void Should_AcceptTheBody_When_ItIsExactlyTheCeiling() =>
        Assert.That(
            ReviewCommentEdit.Validate(new ReviewCommentBody(new string('x', ReviewCommentEdit.MaxBody), null), null),
            Is.InstanceOf<ReviewCommentEdit.Outcome.Valid>());

    [Test]
    public void Should_RefuseTheParent_When_ItDidNotResolveInThisReview() =>
        Assert.That(FieldsOf(ReviewCommentEdit.Validate(new ReviewCommentBody("Reply", TestIds.Next()), null)), Is.EqualTo(new[] { "parentId" }));

    [Test]
    public void Should_RefuseTheParent_When_ItIsAReply()
    {
        var root = Root();
        var reply = CommentEntity.Of(TestIds.Next(), root.CompanyId, root.ReviewId, root.Id, "Reply", TestIds.Next(), ReviewTestRows.At);

        Assert.That(FieldsOf(ReviewCommentEdit.Validate(new ReviewCommentBody("Deeper", reply.Id), reply)), Is.EqualTo(new[] { "parentId" }));
    }
}
