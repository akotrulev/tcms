using Tcms.Tracker.Boards;
using Tcms.Tracker.Workflow;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>A transition's refusal as a board move's, and the outcome word the span and the counter carry.</summary>
[TestFixture]
public sealed class BoardMoveMappingTests
{
    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return Refused(
            new TransitionOutcome.NotAllowed("New", "Done"), new BoardMoveOutcome.NotAllowed("New", "Done"), "not_allowed");
        yield return Refused(
            new TransitionOutcome.CloseRefused("Ask."), new BoardMoveOutcome.CloseRefused("Ask."), "close_refused");
        yield return Refused(new TransitionOutcome.Stale(), new BoardMoveOutcome.Stale(), "stale");
        yield return Refused(new TransitionOutcome.UnknownStack(), new BoardMoveOutcome.UnknownStack(), "unknown_stack");
        yield return Refused(
            new TransitionOutcome.PlacementRefused("stack-archived", "Archived."),
            new BoardMoveOutcome.PlacementRefused("stack-archived", "Archived."),
            "placement_refused");

        static TestCaseData Refused(TransitionOutcome from, BoardMoveOutcome to, string name) =>
            new TestCaseData(from, to, name).SetName($"Should_RefuseTheMoveAs_{name}");
    }

    [TestCaseSource(nameof(Refusals))]
    public void Should_CarryTheTransitionsRefusal(object outcome, object expected, string name)
    {
        var refusal = BoardMoveService.RefusalOf((TransitionOutcome)outcome);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(expected));
            Assert.That(BoardMoveService.NameOf((BoardMoveOutcome)expected), Is.EqualTo(name));
        });
    }

    [Test]
    public void Should_RefuseNothing_When_TheStatusIsUnknownToTheWorkflow() =>
        Assert.That(BoardMoveService.RefusalOf(new TransitionOutcome.UnknownStatus()), Is.Null);
}
