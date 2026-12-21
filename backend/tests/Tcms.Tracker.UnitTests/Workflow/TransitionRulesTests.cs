using Tcms.Http;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Workflow;
using Tcms.Http.Contract;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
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

    [Test]
    public void Should_NameTheLegalTargetsInWorkflowOrder()
    {
        var catalogue = new IssueCatalogue(
            new Dictionary<Guid, Tcms.Tracker.Persistence.IssueType>(),
            new[]
            {
                IssueStatusRow.Create(First, default, default, "New", IssueStatusKind.NOT_STARTED, 0),
                IssueStatusRow.Create(Second, default, default, "To do", IssueStatusKind.NOT_STARTED, 2),
                IssueStatusRow.Create(Third, default, default, "Done", IssueStatusKind.DONE, 1),
            }.ToDictionary(status => status.Id));

        var names = TransitionRules.LegalNames(catalogue, [Second, Third, Guid.Empty]);

        Assert.That(names, Is.EqualTo(new[] { "Done", "To do" }));
    }

    [TestCase(new[] { "To do", "Done" }, " From Working it can go to To do, Done.")]
    [TestCase(new string[0], "")]
    [TestCase(null, "")]
    public void Should_SayWhereTheIssueCanGo_When_TheMoveIsRefused(string[]? legal, string said)
    {
        var problem = TransitionRefusals.NotAllowed("Working", "In review", legal).Problem;

        Assert.That(
            problem.Detail,
            Is.EqualTo(
                "This project's workflow does not allow an issue to go from Working to In review. Someone who can edit the workflow "
                + "can add that step." + said));
    }
}
