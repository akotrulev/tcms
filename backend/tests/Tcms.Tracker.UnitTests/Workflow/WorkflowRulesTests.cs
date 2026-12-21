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

    private static readonly StatusRoleFact ToDo = new(First, "To do", IssueStatusRole.TO_DO);
    private static readonly StatusRoleFact Finished = new(Second, "Done", IssueStatusRole.DONE);
    private static readonly StatusRoleFact Custom = new(Third, "Won't do", null);

    private static SubmittedStatus Kept(StatusRoleFact stored, string name, IssueStatusRole? role) =>
        new(stored.Id, name, IssueStatusKind.IN_PROGRESS, 0, role);

    [Test]
    public void Should_Accept_When_EveryStatusKeepsItsRoleAndMayBeRenamed() =>
        Assert.That(
            WorkflowRules.RoleRefusal(
                [ToDo, Finished, Custom],
                [Kept(ToDo, "Queue", IssueStatusRole.TO_DO), Kept(Finished, "Shipped", IssueStatusRole.DONE), Kept(Custom, "Dropped", null)]),
            Is.Null);

    [Test]
    public void Should_Refuse400NamingTheStatus_When_ARoleIsChanged()
    {
        var refusal = WorkflowRules.RoleRefusal(
            [ToDo, Finished], [Kept(ToDo, "To do", IssueStatusRole.WORKING), Kept(Finished, "Done", IssueStatusRole.DONE)]);

        Assert.That(StatusErrors(refusal), Has.Count.EqualTo(1).And.Some.Contain("To do"));
    }

    [Test]
    public void Should_Refuse400_When_ARoleIsDropped() =>
        Assert.That(
            WorkflowRules.RoleRefusal([ToDo, Finished], [Kept(ToDo, "To do", null), Kept(Finished, "Done", IssueStatusRole.DONE)]),
            Is.InstanceOf<WorkflowOutcome.Invalid>());

    [Test]
    public void Should_Refuse400_When_ANewStatusClaimsARole() =>
        Assert.That(
            WorkflowRules.RoleRefusal(
                [ToDo, Finished],
                [Kept(ToDo, "To do", IssueStatusRole.TO_DO), Kept(Finished, "Done", IssueStatusRole.DONE), Submitted("Extra") with { Role = IssueStatusRole.WORKING }]),
            Is.InstanceOf<WorkflowOutcome.Invalid>());

    [Test]
    public void Should_Refuse422NamingTheStatusAndItsRole_When_AStatusWithARoleIsLeftOut()
    {
        var refusal = WorkflowRules.RoleRefusal([ToDo, Finished, Custom], [Kept(Finished, "Done", IssueStatusRole.DONE), Kept(Custom, "Won't do", null)]);

        Assert.That(refusal, Is.EqualTo(new WorkflowOutcome.StatusHasRole("To do", IssueStatusRole.TO_DO)));
    }

    [Test]
    public void Should_AllowRemoving_When_TheStatusHoldsNoRole() =>
        Assert.That(
            WorkflowRules.RoleRefusal([ToDo, Finished, Custom], [Kept(ToDo, "To do", IssueStatusRole.TO_DO), Kept(Finished, "Done", IssueStatusRole.DONE)]),
            Is.Null);

    [Test]
    public void Should_AnswerTheRole_When_TheStatusHoldingDoneIsLeftOutOfADocumentWithNoDoneStatus() =>
        Assert.That(
            WorkflowRules.Refusal(Document(Submitted("Only")), [Finished]),
            Is.EqualTo(new WorkflowOutcome.StatusHasRole("Done", IssueStatusRole.DONE)));

    [Test]
    public void Should_AnswerThePlainerRefusal_When_TheDocumentHasNoStatusAtAll() =>
        Assert.That(
            StatusErrors(WorkflowRules.Refusal(Document(), [ToDo, Finished])), Is.EqualTo(new[] { "A project needs at least one status." }));

    [Test]
    public void Should_FallBackToTheDocumentsOwnRefusals_When_EveryRoleIsKept() =>
        Assert.That(
            WorkflowRules.Refusal(Document(Kept(ToDo, "To do", IssueStatusRole.TO_DO)), [ToDo]),
            Is.InstanceOf<WorkflowOutcome.LastDoneStatus>());
}
