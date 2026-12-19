using Tcms.Http.Contract;
using Tcms.Repository.Cases;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>The audit verb of a case's status move: where it landed, and for <c>DRAFT</c> where it came from.</summary>
[TestFixture]
public sealed class CaseStatusServiceTests
{
    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.IN_REVIEW, "case.submitted")]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.APPROVED, "case.approved")]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.DEPRECATED, "case.deprecated")]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.DRAFT, "case.unapproved")]
    [TestCase(LifecycleStatus.DEPRECATED, LifecycleStatus.DRAFT, "case.revived")]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.DRAFT, "case.withdrawn")]
    public void Should_GiveEachActItsOwnVerb_When_TheStatusMoves(LifecycleStatus previous, LifecycleStatus target, string verb) =>
        Assert.That(CaseStatusService.ActionFor(previous, target), Is.EqualTo(verb));

    [Test]
    public void Should_PriceTheEdgesWithTheCaseKeys_When_TheLadderAsksWhatAMoveNeeds() =>
        Assert.That(CaseStatusService.Keys, Is.EqualTo(new LifecycleLadder.Keys("case:edit", "case:approve")));
}
