using Tcms.Execution.Statistics;
using Tcms.Http.Contract;
using static Tcms.Execution.UnitTests.Statistics.PlanRows;

namespace Tcms.Execution.UnitTests.Statistics;

[TestFixture]
public sealed class PlanAggregationTrendTests
{
    [Test]
    public void Should_PlotEachRunAtItsLastResult_When_RunsOverlap()
    {
        var trend = PlanAggregation.TrendOf(
        [
            Row(1, 1, StatusKind.PASSED, 1, run: 1),
            Row(2, 2, StatusKind.FAILED, 9, run: 1),
            Row(3, 3, StatusKind.PASSED, 1, run: 1),
            Row(4, 1, StatusKind.PASSED, 3, run: 2),
            Row(5, 2, StatusKind.UNTESTED, run: 3),
        ]);

        Assert.That(trend, Is.EqualTo(new[] { new Trend(Day(3), 100.0, "TR-2"), new Trend(Day(9), 66.7, "TR-1") }));
    }

    [Test]
    public void Should_UseTheRunsStart_When_AVerdictHasNoInstant()
    {
        var trend = PlanAggregation.TrendOf([Row(1, 1, StatusKind.PASSED, runStarted: 4)]);

        Assert.That(trend.Single().ExecutedAt, Is.EqualTo(Day(4)));
    }

    [Test]
    public void Should_Fail_When_AVerdictHasNoInstantAtAll() =>
        Assert.That(() => PlanAggregation.TrendOf([Row(1, 1, StatusKind.PASSED)]), Throws.InvalidOperationException);

    [Test]
    public void Should_Fail_When_ALiveRowNamesNoRun() =>
        Assert.That(
            () => PlanAggregation.TrendOf([Row(1, 1, StatusKind.PASSED, 1) with { RunKey = null }]),
            Throws.InvalidOperationException);

    [Test]
    public void Should_PlotTheFactLogsRuns_When_TheRollupServes()
    {
        var trend = PlanAggregation.TrendOf(
        [
            new PlanTrendRow("TR-2", Day(2).UtcDateTime, 1, 3),
            new PlanTrendRow("TR-3", Day(1).UtcDateTime, 0, 0),
            new PlanTrendRow("TR-1", Day(2).UtcDateTime, 1, 1),
        ]);

        Assert.That(trend, Is.EqualTo(new[] { new Trend(Day(2), 100.0, "TR-1"), new Trend(Day(2), 33.3, "TR-2") }));
    }

    [Test]
    public void Should_ReportTheNewestInstant_When_RowsDiffer() =>
        Assert.That(
            PlanAggregation.LatestExecutionAt(
                [Row(1, 1, StatusKind.PASSED, 2), Row(2, 2, StatusKind.UNTESTED), Row(3, 3, StatusKind.FAILED, 1)]),
            Is.EqualTo(Day(2)));

    [TestCase(14, false)]
    [TestCase(15, true)]
    public void Should_BeStale_When_TheLastResultIsOlderThanAFortnight(int age, bool stale) =>
        Assert.That(PlanAggregation.IsStale(Day(0), Day(age)), Is.EqualTo(stale));

    [Test]
    public void Should_NotBeStale_When_NothingWasEverRecorded() =>
        Assert.That(PlanAggregation.IsStale(null, Day(400)), Is.False);

    [Test]
    public void Should_OfferNoPassRate_When_ThereIsNothingToDivideBy() =>
        Assert.That(PlanAggregation.Actuals(0, 0, 0).Keys, Is.EquivalentTo(new[] { "coverage" }));

    [Test]
    public void Should_OfferThePassRateOverTheTotal_When_ThePlanHasCases() =>
        Assert.That(PlanAggregation.Actuals(1, 4, 50)["pass_rate"], Is.EqualTo(25.0));
}
