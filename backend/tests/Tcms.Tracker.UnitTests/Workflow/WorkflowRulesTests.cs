using Tcms.Http.Contract;
using Tcms.Tracker.Workflow;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Workflow;

[TestFixture]
public sealed class WorkflowRulesTests
{
    private static readonly SubmittedStatus Done = Submitted("Done", IssueStatusKind.DONE);

    private static IReadOnlyList<string> StatusErrors(WorkflowOutcome? refusal) =>
        ((WorkflowOutcome.Invalid)refusal!).Errors["statuses"];

    [Test]
    public void Should_AskForAStatus_When_TheDocumentHasNone() =>
        Assert.That(
            StatusErrors(WorkflowRules.Refusal(Document())), Is.EqualTo(new[] { "A project needs at least one status." }));

    [Test]
    public void Should_RefuseTheDocument_When_NoStatusMeansDone() =>
        Assert.That(WorkflowRules.Refusal(Document(Submitted("New"))), Is.InstanceOf<WorkflowOutcome.LastDoneStatus>());

    [Test]
    public void Should_NameEveryBadName_When_OneIsBlankAndOneRepeats()
    {
        var refusal = WorkflowRules.Refusal(Document(Submitted("New"), Submitted("  "), Submitted(" new "), Done));

        Assert.That(
            StatusErrors(refusal), Is.EqualTo(new[] { "Every status needs a name.", "Two statuses are both called new." }));
    }

    [Test]
    public void Should_NameBoth_When_TwoStatusesAreBlocking()
    {
        var refusal = WorkflowRules.Refusal(
            Document(Submitted("Blocked ", blocking: true), Submitted("Rework", blocking: true), Done));

        Assert.That(((WorkflowOutcome.TwoBlockingStatuses)refusal!).Names, Is.EqualTo(new[] { "Blocked", "Rework" }));
    }

    [Test]
    public void Should_Accept_When_TheDocumentHasOneBlockingStatusAndADone() =>
        Assert.That(WorkflowRules.Refusal(Document(Submitted("Blocked", blocking: true), Done)), Is.Null);

    [Test]
    public void Should_StoreEachLegalPairOnce_When_TheMatrixHoldsStrayCells()
    {
        var submitted = new[]
        {
            new Transitions(First, Second),
            new Transitions(First, Second),
            new Transitions(Second, First),
            new Transitions(First, First),
            new Transitions(First, Third),
            new Transitions(Third, First),
        };

        var stored = WorkflowRules.Moves(submitted, new HashSet<Guid> { First, Second });

        Assert.That(
            stored.Select(move => (move.FromStatusId, move.ToStatusId)), Is.EqualTo(new[] { (First, Second), (Second, First) }));
    }
}
