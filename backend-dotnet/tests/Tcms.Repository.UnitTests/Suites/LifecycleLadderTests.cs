using Tcms.Http.Contract;
using Tcms.Project;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>
/// §6g's ladder as a pure function — <c>LifecycleLadderTest</c> in the Java, over all sixteen pairs. The endpoint tests assert the
/// wiring (that each caller passes its own keys and the row's stored status); these assert the rule.
/// </summary>
[TestFixture]
public sealed class LifecycleLadderTests
{
    private static readonly LifecycleLadder.Keys Keys = new("edit", "approve");

    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.DRAFT, "edit")]
    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.IN_REVIEW, "edit")]
    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.APPROVED, "approve")]
    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.DEPRECATED, "edit")]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.DRAFT, "edit")]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.IN_REVIEW, "edit")]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.APPROVED, "approve")]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.DEPRECATED, "edit")]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.DRAFT, "approve")]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.IN_REVIEW, "approve")]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.APPROVED, "approve")]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.DEPRECATED, "approve")]
    [TestCase(LifecycleStatus.DEPRECATED, LifecycleStatus.DRAFT, "edit")]
    [TestCase(LifecycleStatus.DEPRECATED, LifecycleStatus.IN_REVIEW, "edit")]
    [TestCase(LifecycleStatus.DEPRECATED, LifecycleStatus.APPROVED, "approve")]
    [TestCase(LifecycleStatus.DEPRECATED, LifecycleStatus.DEPRECATED, "edit")]
    public void Should_AskTheKeyOfTheWholeEdge_When_AMoveIsGated(LifecycleStatus current, LifecycleStatus requested, string expected) =>
        Assert.That(LifecycleLadder.PermissionFor(current, requested, Keys), Is.EqualTo(expected), $"{current} → {requested}");

    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.IN_REVIEW)]
    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.DEPRECATED)]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.DRAFT)]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.APPROVED)]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.DEPRECATED)]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.DRAFT)]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.DEPRECATED)]
    [TestCase(LifecycleStatus.DEPRECATED, LifecycleStatus.DRAFT)]
    public void Should_Move_When_TheLadderHasTheEdge(LifecycleStatus current, LifecycleStatus requested) =>
        Assert.That(LifecycleLadder.Decide(current, requested, "suite"), Is.EqualTo(new LifecycleLadder.Decision.Move(requested)));

    [TestCase(LifecycleStatus.DRAFT)]
    [TestCase(LifecycleStatus.IN_REVIEW)]
    [TestCase(LifecycleStatus.APPROVED)]
    [TestCase(LifecycleStatus.DEPRECATED)]
    public void Should_BeUnchanged_When_TheSuiteIsAlreadyThere(LifecycleStatus status) =>
        Assert.That(LifecycleLadder.Decide(status, status, "suite"), Is.TypeOf<LifecycleLadder.Decision.Unchanged>());

    [Test]
    public void Should_RefuseAnApprovedSuiteBeingSubmitted_When_ItMustFirstReturnToDraft() =>
        Assert.That(
            LifecycleLadder.Decide(LifecycleStatus.APPROVED, LifecycleStatus.IN_REVIEW, "suite"),
            Is.EqualTo(new LifecycleLadder.Decision.Refused("Only a draft suite can be submitted for review. Return this suite to draft first.")));

    [Test]
    public void Should_RefuseApprovingADraft_When_ApprovalIsReachableOnlyFromReview() =>
        Assert.That(
            LifecycleLadder.Decide(LifecycleStatus.DRAFT, LifecycleStatus.APPROVED, "case"),
            Is.EqualTo(new LifecycleLadder.Decision.Refused("A case is approved after it has been reviewed. Submit it for review first.")));

    [TestCase(LifecycleStatus.IN_REVIEW)]
    [TestCase(LifecycleStatus.APPROVED)]
    public void Should_RefuseARetiredSuiteReenteringReview_When_ItHasNotBeenRevived(LifecycleStatus requested) =>
        Assert.That(
            LifecycleLadder.Decide(LifecycleStatus.DEPRECATED, requested, "suite"),
            Is.EqualTo(new LifecycleLadder.Decision.Refused(
                "This suite has been deprecated. Return it to draft before taking it through review again.")));

    [Test]
    public void Should_Throw_When_TheRequestedStatusIsNotOneTheLadderKnows() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LifecycleLadder.Decide(LifecycleStatus.DRAFT, (LifecycleStatus)99, "suite"));

    [Test]
    public void Should_Throw_When_TheKeysAreMissing() =>
        Assert.Throws<ArgumentNullException>(() => LifecycleLadder.PermissionFor(LifecycleStatus.DRAFT, LifecycleStatus.DRAFT, null!));

    [TestCase(LifecycleStatus.DRAFT, ReviewStanding.OutsideReview)]
    [TestCase(LifecycleStatus.DEPRECATED, ReviewStanding.OutsideReview)]
    [TestCase(LifecycleStatus.IN_REVIEW, ReviewStanding.InReview)]
    [TestCase(LifecycleStatus.APPROVED, ReviewStanding.Approved)]
    public void Should_MapTheStatusOntoItsReviewStanding_When_TheReviewRecordIsTold(LifecycleStatus status, ReviewStanding expected) =>
        Assert.That(LifecycleLadder.StandingOf(status), Is.EqualTo(expected));
}
