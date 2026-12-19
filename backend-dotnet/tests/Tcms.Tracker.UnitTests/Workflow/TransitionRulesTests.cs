using Tcms.Http.Contract;
using Tcms.Tracker.Workflow;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Workflow;

[TestFixture]
public sealed class TransitionRulesTests
{
    [Test]
    public void Should_Allow_When_TheWorkflowListsTheTarget() =>
        Assert.That(TransitionRules.Refusal(Status(First, "New"), Status(Second, "Refining"), null, [Second]), Is.Null);

    [Test]
    public void Should_NameBothStatuses_When_TheWorkflowDoesNotListTheTarget()
    {
        var refusal = TransitionRules.Refusal(Status(First, "New"), Status(Second, "Done"), null, [Third]);

        Assert.That(refusal, Is.EqualTo(new TransitionOutcome.NotAllowed("New", "Done")));
    }

    [Test]
    public void Should_AllowTheOriginWithNoRow_When_TheIssueIsBlocked() =>
        Assert.That(
            TransitionRules.Refusal(Status(First, "Blocked", blocking: true), Status(Second, "In progress"), Second, []), Is.Null);

    [Test]
    public void Should_Refuse_When_AStatusThatDoesNotBlockHoldsARememberedOrigin() =>
        Assert.That(
            TransitionRules.Refusal(Status(First, "In review"), Status(Second, "In progress"), Second, []),
            Is.InstanceOf<TransitionOutcome.NotAllowed>());

    [Test]
    public void Should_RefuseBlocked_When_TheIssueIsDoneEvenWithARowForIt()
    {
        var refusal = TransitionRules.Refusal(
            Status(First, "Done", IssueStatusKind.DONE), Status(Second, "Blocked", blocking: true), null, [Second]);

        Assert.That(refusal, Is.EqualTo(new TransitionOutcome.BlockingFromDone("Done")));
    }
}
