using Tcms.Execution.History;
using Tcms.Execution.Statistics;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http.Contract;
using static Tcms.Execution.UnitTests.Statistics.PlanRows;

namespace Tcms.Execution.UnitTests.History;

[TestFixture]
public sealed class SuiteTalliesTests
{
    private static SuiteRunRow Row(int updated, int? executed = 1) =>
        new(
            TestIds.Of(1),
            TestIds.Of(2),
            SuiteVersionNo: 3,
            Passed: 4,
            Failed: 3,
            Blocked: 2,
            Skipped: 1,
            NotRun: 5,
            Total: 15,
            executed is { } day ? Day(day).UtcDateTime : null,
            Day(updated).UtcDateTime);

    [Test]
    public void Should_CarryTheFrozenVersionAndTheCounts_When_ReadFromTheRollup() =>
        Assert.That(SuiteTallies.Of(Row(2)), Is.EqualTo(new SuiteTally(new ResultCounts(2, 3, 5, 4, 1, 15), Day(1), 3)));

    [Test]
    public void Should_HaveNoInstant_When_TheRollupRowRecordedNothing() =>
        Assert.That(SuiteTallies.Of(Row(2, executed: null)).LastExecutedAt, Is.Null);

    [Test]
    public void Should_ReportTheStalestRow_When_RollupRowsDifferInAge() =>
        Assert.That(SuiteTallies.ComputedAt([Row(5), Row(2)]), Is.EqualTo(Day(2)));

    [Test]
    public void Should_HaveNoComputedInstant_When_EveryEntryIsLive() => Assert.That(SuiteTallies.ComputedAt([]), Is.Null);

    private static VersionMark Mark(int version, int day) => new(version, Day(day), null, null);

    [TestCase(0, 1)]
    [TestCase(2, 2)]
    [TestCase(5, 2)]
    [TestCase(6, 4)]
    public void Should_UseTheNewestMarkAtOrBeforeTheInstant_When_MarksAreOutOfOrder(int day, int version)
    {
        // Version 3 is stamped later than version 4, as a backfilled row would be.
        VersionMark[] marks = [Mark(1, 1), Mark(2, 2), Mark(3, 8), Mark(4, 6)];

        Assert.That(SuiteTallies.VersionAt(marks, Day(day)), Is.EqualTo(version));
    }

    [Test]
    public void Should_TakeTheHigherNumber_When_TwoMarksShareAnInstant() =>
        Assert.That(SuiteTallies.VersionAt([Mark(3, 1), Mark(2, 1)], Day(1)), Is.EqualTo(3));
}
