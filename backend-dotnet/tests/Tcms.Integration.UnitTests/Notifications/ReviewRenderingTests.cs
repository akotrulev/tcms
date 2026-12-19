using Tcms.Integration.Notifications;
using Tcms.Project;

namespace Tcms.Integration.UnitTests.Notifications;

/// <summary>The Java <c>ReviewRenderingTest</c>: what a review notice says, including when a row has gone.</summary>
public sealed class ReviewRenderingTests
{
    private static readonly ReviewSubject Case12 = new("CASE-12", "Login rejects a wrong password");

    [Test]
    public void Should_NameReviewerAndArtifact_When_AReviewIsRequested()
    {
        var notice = NotificationTexts.ReviewRequested(Payloads.Requested(), "Online Banking", Case12, "M. Reviewer", "L. Lead");

        Assert.Multiple(() =>
        {
            Assert.That(notice.Title, Is.EqualTo("Review requested from M. Reviewer"));
            Assert.That(notice.Summary, Is.EqualTo("L. Lead asked for a review of CASE-12 — Login rejects a wrong password"));
            Assert.That(notice.Facts.Select(fact => fact.Label), Is.EqualTo(new[] { "Project", "Reviewer", "Asked by", "Test case" }));
        });
    }

    [Test]
    public void Should_SayTheyAreGone_When_PeopleNoLongerResolve()
    {
        var notice = NotificationTexts.ReviewRequested(
            Payloads.Requested(ReviewSubjectType.Suite), "Online Banking", Case12, null, null);

        Assert.Multiple(() =>
        {
            Assert.That(notice.Title, Is.EqualTo("Review requested from someone who is no longer on the instance"));
            Assert.That(notice.Summary, Does.StartWith("someone who is no longer on the instance asked"));
        });
    }

    [TestCase(ReviewSubjectType.Case, "test case")]
    [TestCase(ReviewSubjectType.Suite, "suite")]
    [TestCase(ReviewSubjectType.Plan, "test plan")]
    [TestCase(ReviewSubjectType.Doc, "documentation page")]
    public void Should_DescribeByKindAndNeverById_When_TheSubjectWasDeleted(ReviewSubjectType type, string noun)
    {
        var text = NotificationTexts.ReviewApproved(Payloads.Approved(type), "Online Banking", null, null, null).AsPlainText();

        Assert.That(text, Does.Contain($"a {noun} that has since been deleted").And.Not.Contain(Payloads.Id.ToString()));
    }

    [Test]
    public void Should_NotReadAsAnApproval_When_APeerEndorses()
    {
        var notice = NotificationTexts.ReviewEndorsed(Payloads.Verdict(), "Online Banking", Case12, "M. Reviewer", "A. Author");

        Assert.Multiple(() =>
        {
            Assert.That(notice.Title.ToUpperInvariant(), Does.Not.Contain("APPROV"));
            Assert.That(notice.Facts.Select(fact => fact.Label), Is.EqualTo(new[] { "Project", "Test case", "Reviewer", "Submitted by" }));
        });
    }

    [Test]
    public void Should_CarryThePeersWords_When_ChangesAreRequestedWithAComment()
    {
        var notice = NotificationTexts.ReviewChangesRequested(
            Payloads.Verdict(comment: "Step 3 asserts nothing"), "Online Banking", Case12, "M. Reviewer", "A. Author");

        Assert.Multiple(() =>
        {
            Assert.That(notice.Title, Is.EqualTo("Changes requested by M. Reviewer"));
            Assert.That(notice.Facts.Select(fact => fact.Value), Does.Contain("Step 3 asserts nothing"));
        });
    }

    [Test]
    public void Should_OmitCommentAndSubmitter_When_ThereAreNone()
    {
        var notice = NotificationTexts.ReviewChangesRequested(Payloads.Verdict(), "Online Banking", Case12, "M. Reviewer", null);

        Assert.That(notice.Facts.Select(fact => fact.Label), Is.EqualTo(new[] { "Project", "Test case", "Reviewer" }));
    }

    [Test]
    public void Should_NameTheReviewedVersion_When_Approved()
    {
        var notice = NotificationTexts.ReviewApproved(
            Payloads.Approved(ReviewSubjectType.Case, 3), "Online Banking", Case12, "L. Lead", "A. Author");

        Assert.Multiple(() =>
        {
            Assert.That(notice.Title, Is.EqualTo("Test case approved — CASE-12 — Login rejects a wrong password"));
            Assert.That(notice.Facts, Does.Contain(new NotificationFact("Version", "v3")));
            Assert.That(notice.Facts, Does.Contain(new NotificationFact("Approved by", "L. Lead")));
            Assert.That(notice.Facts, Does.Contain(new NotificationFact("Submitted by", "A. Author")));
        });
    }
}
