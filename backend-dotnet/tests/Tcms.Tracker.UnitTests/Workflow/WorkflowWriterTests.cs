using Tcms.Http.Contract;
using Tcms.Tracker.Workflow;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;

namespace Tcms.Tracker.UnitTests.Workflow;

[TestFixture]
public sealed class WorkflowWriterTests
{
    [Test]
    public void Should_GiveANewTypeTheUnchosenIcon_When_ItIsAdded()
    {
        var created = IssueTypeEntity.Create(First, default, default, "Tech Debt", IssueLevel.STORY, true, 6);

        Assert.That((created.IconCode, created.Level, created.Position), Is.EqualTo(("?", "STORY", 6)));
    }

    [Test]
    public void Should_AskForAStatus_When_TheBodyNamesNoStatuses()
    {
        var document = new WorkflowBody(null, null, null).Read().Document!;

        Assert.That(WorkflowRules.Refusal(document), Is.InstanceOf<WorkflowOutcome.Invalid>());
    }

    [Test]
    public void Should_AllowTheMoveIntoBlocked_When_TheIssueIsNotDone() =>
        Assert.That(
            TransitionRules.Refusal(Status(First, "In progress"), Status(Second, "Blocked", blocking: true), null, [Second]),
            Is.Null);
}
