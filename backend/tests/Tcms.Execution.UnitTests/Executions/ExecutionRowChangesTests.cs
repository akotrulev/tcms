using Tcms.Execution.Persistence;
using Tcms.Execution.UnitTests.Runs;

namespace Tcms.Execution.UnitTests.Executions;

/// <summary>The rows a verdict and an assignment write.</summary>
[TestFixture]
public sealed class ExecutionRowChangesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static TestExecution Row() =>
        TestExecution.Materialise(
            TestIds.Of(1), TestIds.Of(2), TestIds.Of(3), TestIds.Of(4), TestIds.Of(5), TestIds.Of(6), null, "4.10", Now);

    [Test]
    public void Should_ReplaceTheWholeVerdictAndBumpTheVersion_When_ItIsAmended()
    {
        var row = Row();
        row.Record(TestIds.Of(7), TestIds.Of(8), TestIds.Of(9), "Took a while.", 4500, Now);

        row.Record(TestIds.Of(10), TestIds.Of(11), tokenId: null, comment: null, durationMs: null, Now.AddHours(1));

        Assert.That(
            (row.StatusId, row.ExecutedBy, row.ExecutedByToken, row.Comment, row.DurationMs, row.ExecutedAt, row.LockVersion),
            Is.EqualTo((
                (Guid?)TestIds.Of(10), (Guid?)TestIds.Of(11), (Guid?)null, (string?)null, (long?)null,
                (DateTime?)Now.AddHours(1).UtcDateTime, 2L)));
    }

    [Test]
    public void Should_LeaveTheVerdictAlone_When_TheRowIsHandedOn()
    {
        var row = Row();

        row.AssignTo(TestIds.Of(7), Now.AddHours(1));

        Assert.That(
            (row.AssigneeId, row.StatusId, row.ExecutedAt, row.UpdatedAt, row.LockVersion),
            Is.EqualTo(((Guid?)TestIds.Of(7), (Guid?)null, (DateTime?)null, Now.AddHours(1).UtcDateTime, 1L)));
    }

    [Test]
    public void Should_HoldTheLastVerdict_When_AStepIsAmended()
    {
        var step = StepOutcome.Record(TestIds.Of(1), TestIds.Of(2), TestIds.Of(3), TestIds.Of(4), TestIds.Of(5), "first");

        step.Amend(null, "second");

        Assert.That((step.StatusId, step.Comment), Is.EqualTo(((Guid?)null, "second")));
    }
}
