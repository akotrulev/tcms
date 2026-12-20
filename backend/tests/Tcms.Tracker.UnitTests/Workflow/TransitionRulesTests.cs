using Tcms.Tracker.Workflow;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Workflow;

[TestFixture]
public sealed class TransitionRulesTests
{
    [Test]
    public void Should_Allow_When_TheWorkflowListsTheTarget() =>
        Assert.That(TransitionRules.Refusal(Status(First, "New"), Status(Second, "Refining"), [Second]), Is.Null);

    [Test]
    public void Should_NameBothStatuses_When_TheWorkflowDoesNotListTheTarget()
    {
        var refusal = TransitionRules.Refusal(Status(First, "New"), Status(Second, "Done"), [Third]);

        Assert.That(refusal, Is.EqualTo(new TransitionOutcome.NotAllowed("New", "Done")));
    }
}
