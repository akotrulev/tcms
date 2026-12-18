using Tcms.Execution.Plans;
using Tcms.Project;

namespace Tcms.Execution.UnitTests.Plans;

/// <summary>The ladder's nine pairs and the Java's two refusals (<c>PlanLifecycle.java</c>).</summary>
[TestFixture]
public sealed class PlanLifecycleTests
{
    [TestCase("DRAFT", "DRAFT", "plan:edit")]
    [TestCase("DRAFT", "IN_REVIEW", "plan:edit")]
    [TestCase("DRAFT", "APPROVED", "plan:approve")]
    [TestCase("IN_REVIEW", "DRAFT", "plan:edit")]
    [TestCase("IN_REVIEW", "IN_REVIEW", "plan:edit")]
    [TestCase("IN_REVIEW", "APPROVED", "plan:approve")]
    [TestCase("APPROVED", "DRAFT", "plan:approve")]
    [TestCase("APPROVED", "IN_REVIEW", "plan:approve")]
    [TestCase("APPROVED", "APPROVED", "plan:approve")]
    public void Should_PriceTheEdge_When_BothEndsAreKnown(string current, string requested, string permission) =>
        Assert.That(PlanLifecycle.PermissionFor(current, requested), Is.EqualTo(permission));

    [TestCase("DRAFT", "IN_REVIEW")]
    [TestCase("IN_REVIEW", "APPROVED")]
    [TestCase("IN_REVIEW", "DRAFT")]
    [TestCase("APPROVED", "DRAFT")]
    public void Should_Move_When_TheLadderHasTheEdge(string current, string requested) =>
        Assert.That(PlanLifecycle.Decide(current, requested), Is.EqualTo(new PlanLifecycle.Decision.Move(requested)));

    [TestCase("DRAFT")]
    [TestCase("IN_REVIEW")]
    [TestCase("APPROVED")]
    public void Should_ChangeNothing_When_ThePlanIsAlreadyThere(string status) =>
        Assert.That(PlanLifecycle.Decide(status, status), Is.EqualTo(new PlanLifecycle.Decision.Unchanged()));

    [TestCase("APPROVED", "IN_REVIEW", "Only a draft plan can be submitted for review. Return this plan to draft first.")]
    [TestCase("DRAFT", "APPROVED", "A plan is approved after it has been reviewed. Submit it for review first.")]
    public void Should_NameTheWayForward_When_TheLadderHasNoEdge(string current, string requested, string sentence) =>
        Assert.That(PlanLifecycle.Decide(current, requested), Is.EqualTo(new PlanLifecycle.Decision.Refused(sentence)));

    [TestCase(" draft ", "DRAFT")]
    [TestCase("in_review", "IN_REVIEW")]
    [TestCase("Approved", "APPROVED")]
    [TestCase("SHIPPED", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void Should_ReadAStatus_When_ItIsOneOfTheThree(string? sent, string? status) =>
        Assert.That(PlanLifecycle.Parse(sent), Is.EqualTo(status));

    [TestCase("DRAFT", ReviewStanding.OutsideReview, "plan.withdrawn")]
    [TestCase("IN_REVIEW", ReviewStanding.InReview, "plan.submitted")]
    [TestCase("APPROVED", ReviewStanding.Approved, "plan.approved")]
    public void Should_TellReviewAndAudit_When_AStatusIsLandedOn(string status, ReviewStanding standing, string action) =>
        Assert.Multiple(() =>
        {
            Assert.That(PlanLifecycle.StandingOf(status), Is.EqualTo(standing));
            Assert.That(PlanLifecycle.ActionFor(status), Is.EqualTo(action));
        });
}
