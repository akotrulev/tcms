using Tcms.Execution.Statistics;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http.Contract;
using static Tcms.Execution.UnitTests.Statistics.PlanRows;

namespace Tcms.Execution.UnitTests.Statistics;

[TestFixture]
public sealed class PlanAggregationResolveTests
{
    private static Guid[] Kept(AggregationPolicy policy, params PlanRow[] rows) =>
        [.. PlanAggregation.Resolve(rows, policy).Select(row => row.ExecutionId)];

    [Test]
    public void Should_KeepEveryRow_When_ThePolicyIsAll() =>
        Assert.That(
            Kept(AggregationPolicy.ALL, Row(1, 1, StatusKind.PASSED, 1), Row(2, 1, StatusKind.FAILED, 2)),
            Is.EqualTo(new[] { TestIds.Of(1), TestIds.Of(2) }));

    [Test]
    public void Should_KeepTheNewestResult_When_ThePolicyIsLatest() =>
        Assert.That(
            Kept(AggregationPolicy.LATEST, Row(1, 1, StatusKind.PASSED, 5), Row(2, 1, StatusKind.FAILED, 2, configuration: 2)),
            Is.EqualTo(new[] { TestIds.Of(1) }));

    [Test]
    public void Should_PreferARecordedRow_When_ALaterRunHasNotRecordedTheCase() =>
        Assert.That(
            Kept(AggregationPolicy.LATEST, Row(1, 1, StatusKind.PASSED, 1), Row(2, 1, StatusKind.UNTESTED)),
            Is.EqualTo(new[] { TestIds.Of(1) }));

    [Test]
    public void Should_BreakATieByExecutionId_When_TwoRowsShareAnInstant() =>
        Assert.That(
            Kept(AggregationPolicy.LATEST, Row(9, 1, StatusKind.FAILED, 1), Row(2, 1, StatusKind.PASSED, 1)),
            Is.EqualTo(new[] { TestIds.Of(9) }));

    [Test]
    public void Should_KeepOnePerEnvironment_When_ThePolicyIsLatestPerConfiguration() =>
        Assert.That(
            Kept(
                AggregationPolicy.LATEST_PER_CONFIG,
                Row(1, 1, StatusKind.PASSED, 1),
                Row(2, 1, StatusKind.FAILED, 2),
                Row(3, 1, StatusKind.PASSED, 1, configuration: 2)),
            Is.EqualTo(new[] { TestIds.Of(2), TestIds.Of(3) }));

    [TestCase(StatusKind.FAILED, StatusKind.BLOCKED)]
    [TestCase(StatusKind.BLOCKED, StatusKind.SKIPPED)]
    [TestCase(StatusKind.SKIPPED, StatusKind.PASSED)]
    [TestCase(StatusKind.PASSED, StatusKind.RETEST)]
    [TestCase(StatusKind.PASSED, StatusKind.UNTESTED)]
    [TestCase(StatusKind.RETEST, StatusKind.WIP)]
    [TestCase(StatusKind.WIP, StatusKind.UNTESTED)]
    public void Should_KeepTheWorse_When_ThePolicyIsWorst(StatusKind worse, StatusKind better)
    {
        var rows = new[] { Row(1, 1, worse, 1), Row(2, 1, better, 2) };

        var kept = PlanAggregation.Resolve(rows, AggregationPolicy.WORST);

        Assert.That(kept.Single().Kind, Is.EqualTo(worse));
    }

    [TestCase(AggregationPolicy.LATEST, true)]
    [TestCase(AggregationPolicy.LATEST_PER_CONFIG, true)]
    [TestCase(AggregationPolicy.WORST, false)]
    [TestCase(AggregationPolicy.ALL, false)]
    public void Should_UseTheRollup_When_OnlyTheNewestResultsAreNeeded(AggregationPolicy policy, bool served) =>
        Assert.That(PlanAggregation.ServedFromRollup(policy), Is.EqualTo(served));

    private static PlanSnapshotRow Snapshot(int @case, int updated = 0) =>
        new(TestIds.Of(100 + @case), TestIds.Of(@case), TestIds.Of(1), "PASSED", Day(0).UtcDateTime, Day(updated).UtcDateTime);

    [Test]
    public void Should_BeComplete_When_EveryRecordedCaseInScopeIsSnapshotted() =>
        Assert.That(
            PlanAggregation.IsComplete(
                new HashSet<Guid> { TestIds.Of(1) }, [Snapshot(1)], [TestIds.Of(1), TestIds.Of(2)]),
            Is.True,
            "case 2 left the scope, and the rollup drops it by design");

    [Test]
    public void Should_BeIncomplete_When_ARecordedCaseInScopeIsMissing() =>
        Assert.That(
            PlanAggregation.IsComplete(
                new HashSet<Guid> { TestIds.Of(1), TestIds.Of(2) }, [Snapshot(1)], [TestIds.Of(2)]),
            Is.False);

    [Test]
    public void Should_ReportTheStalestRow_When_SnapshotRowsDifferInAge() =>
        Assert.That(PlanAggregation.ComputedAt([Snapshot(1, updated: 3), Snapshot(2, updated: 1)]), Is.EqualTo(Day(1)));

    [Test]
    public void Should_HaveNoComputedInstant_When_NothingCameFromARollup() =>
        Assert.That(PlanAggregation.ComputedAt([]), Is.Null);
}
