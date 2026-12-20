using Tcms.Execution.Persistence;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http.Contract;
using EvidenceView = Tcms.Http.Contract.Evidence;

namespace Tcms.Execution.UnitTests.Executions;

/// <summary>A pinned step and condition as an execution serves them.</summary>
[TestFixture]
public sealed class PinnedChecklistTests
{
    private static PinnedStep Step(Guid? id, string? keyword = null) =>
        new(id, 1, keyword, "Submit", "card 4242", "Refunded", null, null);

    private static PinnedCondition Condition(Guid? id, string? title) =>
        new(id, 2, TestIds.Of(3), title, ["A customer exists"], Inline: false, Inherited: true, "Billing");

    [Test]
    public void Should_ServeOnlyItsOwnEvidence_When_AStepHasSome()
    {
        var stepId = TestIds.Of(1);
        var outcome = StepOutcome.Record(TestIds.Of(2), TestIds.Of(3), TestIds.Of(4), stepId, null, null);
        var files = new[] { (Result: outcome.Id, Name: "mine.png"), (Result: TestIds.Of(9), Name: "other.png") }.ToLookup(
            entry => entry.Result,
            entry => new EvidenceView(null, "image/png", default, null, entry.Name, TestIds.Of(5), 3, null, "/content"));

        var served = ExecutionViews.Step(Step(stepId), new Dictionary<Guid, StepOutcome> { [stepId] = outcome }, files);

        Assert.That(served.Evidence.Select(file => file.Filename), Is.EqualTo(new[] { "mine.png" }));
    }

    [Test]
    public void Should_CarryTheVerdictRecordedAgainstTheStep_When_ThereIsOne()
    {
        var stepId = TestIds.Of(1);
        var recorded = StepOutcome.Record(TestIds.Of(2), TestIds.Of(3), TestIds.Of(4), stepId, TestIds.Of(5), "45.00");

        var served = ExecutionViews.Step(Step(stepId, "GIVEN"), new Dictionary<Guid, StepOutcome> { [stepId] = recorded });

        Assert.That(
            (served.StepId, served.Keyword, served.Action, served.StatusId, served.Comment),
            Is.EqualTo((stepId, (StepKeyword?)StepKeyword.GIVEN, "Submit", (Guid?)TestIds.Of(5), "45.00")));
    }

    [Test]
    public void Should_ServeNoVerdictAndNoKeyword_When_TheStepWasNeverMarked()
    {
        var served = ExecutionViews.Step(Step(TestIds.Of(1)), []);

        Assert.That((served.Keyword, served.StatusId, served.Comment), Is.EqualTo(((StepKeyword?)null, (Guid?)null, (string?)null)));
    }

    [Test]
    public void Should_ServeAZeroDeclineCount_When_AConditionWasPinned()
    {
        var served = ExecutionViews.Condition(Condition(TestIds.Of(1), "Signed in"));

        Assert.That(
            (served.Id, served.Position, served.Title, served.Inherited, served.InheritedFrom, served.DeclineCount),
            Is.EqualTo((TestIds.Of(1), 2, "Signed in", true, "Billing", 0L)));
    }

    [Test]
    public void Should_FailLoudly_When_ASnapshotLacksWhatTheContractRequires()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => ExecutionViews.Step(Step(null), []), Throws.InvalidOperationException);
            Assert.That(() => ExecutionViews.Condition(Condition(null, "Signed in")), Throws.InvalidOperationException);
            Assert.That(() => ExecutionViews.Condition(Condition(TestIds.Of(1), null)), Throws.InvalidOperationException);
        });
    }
}
