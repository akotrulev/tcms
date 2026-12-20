using Tcms.Http.Contract;
using Tcms.Tracker.Workflow;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Workflow;

[TestFixture]
public sealed class WorkflowBodyTests
{
    [Test]
    public void Should_KeepAnAbsentIdNullAndNumberByOrder_When_AStatusIsNew()
    {
        var body = new WorkflowBody(
            [new WorkflowStatusBody(First, "Done", "DONE", null), null, new WorkflowStatusBody(null, "Later", "NOT_STARTED", null)],
            null,
            null);

        var statuses = body.Read().Document!.Statuses;

        Assert.That(
            statuses, Is.EqualTo(new[]
            {
                new SubmittedStatus(First, "Done", IssueStatusKind.DONE, 0, null),
                new SubmittedStatus(null, "Later", IssueStatusKind.NOT_STARTED, 1, null),
            }));
    }

    [TestCase(null)]
    [TestCase("done")]
    [TestCase("2")]
    public void Should_NameTheStatuses_When_AKindIsUnreadable(string? kind)
    {
        var body = new WorkflowBody([new WorkflowStatusBody(null, "Done", kind, null)], null, null);

        var (document, errors) = body.Read();

        Assert.Multiple(() =>
        {
            Assert.That(document, Is.Null);
            Assert.That(errors.Keys, Is.EqualTo(new[] { "statuses" }));
        });
    }

    [Test]
    public void Should_NameTheTypes_When_ANamedTypeHasNoLevel()
    {
        var body = new WorkflowBody(null, [new WorkflowTypeBody(null, "Tech Debt", null, true)], null);

        Assert.That(body.Read().Errors.Keys, Is.EqualTo(new[] { "types" }));
    }

    [Test]
    public void Should_SkipANamelessTypeAndAHalfMove_When_TheDocumentIsRead()
    {
        var body = new WorkflowBody(
            null,
            [new WorkflowTypeBody(null, " ", null, null), new WorkflowTypeBody(null, "Bug", "STORY", true)],
            [new WorkflowMoveBody(First, null), new WorkflowMoveBody(null, Second), new WorkflowMoveBody(First, Second)]);

        var document = body.Read().Document!;

        Assert.Multiple(() =>
        {
            Assert.That(document.Types.Select(type => (type.Id, type.Name, type.Level)),
                Is.EqualTo(new[] { (Guid.Empty, "Bug", IssueLevel.STORY) }));
            Assert.That(document.Transitions.Select(move => (move.FromStatusId, move.ToStatusId)),
                Is.EqualTo(new[] { (First, Second) }));
        });
    }

    [Test]
    public void Should_ReadTheRole_When_AStatusNamesOne()
    {
        var body = new WorkflowBody([new WorkflowStatusBody(First, "To do", "NOT_STARTED", "TO_DO")], null, null);

        Assert.That(body.Read().Document!.Statuses.Single().Role, Is.EqualTo(IssueStatusRole.TO_DO));
    }

    [TestCase("to_do")]
    [TestCase("BLOCKED")]
    public void Should_NameTheStatuses_When_ARoleIsUnreadable(string role)
    {
        var body = new WorkflowBody([new WorkflowStatusBody(First, "To do", "NOT_STARTED", role)], null, null);

        var (document, errors) = body.Read();

        Assert.Multiple(() =>
        {
            Assert.That(document, Is.Null);
            Assert.That(errors.Keys, Is.EqualTo(new[] { "statuses" }));
        });
    }
}
