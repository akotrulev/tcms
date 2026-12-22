using Tcms.Http.Contract;
using Tcms.Repository.Dashboard;

namespace Tcms.Repository.UnitTests.Dashboard;

/// <summary>The dashboard's pure rules: the lifecycle row, the automation percentage and the feature labels.</summary>
[TestFixture]
public sealed class DashboardRulesTests
{
    [Test]
    public void Should_TileEveryLifecycleStatusInPipelineOrder_When_NoCaseExists()
    {
        var tiles = DashboardService.Lifecycle(new Dictionary<string, int>());

        Assert.Multiple(() =>
        {
            Assert.That(tiles.Select(tile => tile.Key), Is.EqualTo(new[] { "DRAFT", "IN_REVIEW", "APPROVED", "DEPRECATED" }));
            Assert.That(tiles.Select(tile => tile.Count), Has.All.Zero);
        });
    }

    [Test]
    public void Should_MarkOnlyInReviewAsInfo_When_TilingLifecycle()
    {
        var tiles = DashboardService.Lifecycle(new Dictionary<string, int> { ["IN_REVIEW"] = 3, ["APPROVED"] = 5 });

        Assert.Multiple(() =>
        {
            Assert.That(tiles.Single(tile => tile.Key == "IN_REVIEW").Severity, Is.EqualTo(HealthSignalSeverity.INFO));
            Assert.That(tiles.Where(tile => tile.Key != "IN_REVIEW").Select(tile => tile.Severity), Has.All.EqualTo(HealthSignalSeverity.NEUTRAL));
            Assert.That(tiles.Single(tile => tile.Key == "APPROVED").Count, Is.EqualTo(5));
            Assert.That(((Dictionary<string, object>)tiles[0].Filter)["lifecycleStatus"], Is.EqualTo(new[] { "DRAFT" }));
        });
    }

    [TestCase(0, 0, 0, 0.0)]
    [TestCase(1, 2, 0, 33.3)]
    [TestCase(2, 1, 0, 66.7)]
    [TestCase(1, 7, 0, 12.5)]
    [TestCase(1, 0, 7, 12.5)]
    [TestCase(3, 0, 0, 100.0)]
    public void Should_RoundTheCoverageHalfUpToOneDecimal_When_AutomatedIsOfTheAutomatable(int automated, int toBeAutomated, int manual, double percent)
    {
        Assert.That(DashboardService.CoverageOf(automated, toBeAutomated, manual, 9).CoveragePercent, Is.EqualTo(percent));
    }

    [Test]
    public void Should_LeaveNotAutomatableOutOfTheDenominator_When_CoverageIsComputed()
    {
        var coverage = DashboardService.CoverageOf(1, 1, 0, 100);

        Assert.Multiple(() =>
        {
            Assert.That(coverage.CoveragePercent, Is.EqualTo(50.0));
            Assert.That(coverage.NotAutomatable, Is.EqualTo(100));
        });
    }

    [Test]
    public void Should_JoinAncestorNamesWithAChevron_When_AnAreaHasParents()
    {
        var payments = Guid.Parse("0193f000-0000-7000-8000-00000000f001");
        var refunds = Guid.Parse("0193f000-0000-7000-8000-00000000f002");
        var other = Guid.Parse("0193f000-0000-7000-8000-00000000f003");
        var labels = DashboardService.AreaLabels([Dimension("area", Value(payments, null, "Payments"), Value(refunds, payments, "Refunds")), Dimension("test_type", Value(other, null, "Smoke"))]);

        Assert.Multiple(() =>
        {
            Assert.That(labels[payments], Is.EqualTo("Payments"));
            Assert.That(labels[refunds], Is.EqualTo("Payments › Refunds"));
            Assert.That(labels.ContainsKey(other), Is.False, "only the Area dimension is a dashboard bar");
        });
    }

    [Test]
    public void Should_StopAtTheCycle_When_ParentsPointAtEachOther()
    {
        var first = Guid.Parse("0193f000-0000-7000-8000-00000000f011");
        var second = Guid.Parse("0193f000-0000-7000-8000-00000000f012");

        var labels = DashboardService.AreaLabels([Dimension("area", Value(first, second, "A"), Value(second, first, "B"))]);

        Assert.That(labels[first].Split(" › ").Length, Is.LessThanOrEqualTo(3), "a malformed vocabulary labels a bar and does not hang the page");
    }

    private static ClassificationValue Value(Guid id, Guid? parent, string name) =>
        new(null, id, name, parent, name);

    private static ClassificationDimension Dimension(string key, params ClassificationValue[] values) =>
        new(ClassificationDimensionAppliesTo.CASE, ClassificationDimensionCardinality.SINGLE, true, Guid.Parse("0193f000-0000-7000-8000-00000000f0ff"), key, false, key, values);
}
