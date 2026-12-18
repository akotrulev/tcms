using Tcms.Execution.Statistics;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http.Contract;
using static Tcms.Execution.UnitTests.Statistics.PlanRows;

namespace Tcms.Execution.UnitTests.Statistics;

[TestFixture]
public sealed class PlanAggregationBreakdownTests
{
    [Test]
    public void Should_AddUpToTheTotal_When_CasesHoldNoRow()
    {
        var counts = PlanAggregation.Counts(
            [
                Row(1, 1, StatusKind.PASSED),
                Row(2, 2, StatusKind.FAILED),
                Row(3, 3, StatusKind.BLOCKED),
                Row(4, 4, StatusKind.SKIPPED),
                Row(5, 5, StatusKind.UNTESTED),
                Row(6, 6, StatusKind.RETEST),
                Row(7, 7, StatusKind.WIP),
            ],
            unexecuted: 2);

        Assert.That(counts, Is.EqualTo(new ResultCounts(1, 1, 5, 1, 1, 9)));
    }

    [Test]
    public void Should_CoverOnlyCasesWithAVerdict_When_SomeRowsAreOwedOne()
    {
        PlanRow[] rows = [Row(1, 1, StatusKind.PASSED), Row(2, 2, StatusKind.RETEST), Row(3, 3, StatusKind.UNTESTED)];

        Assert.Multiple(() =>
        {
            Assert.That(PlanAggregation.Covered(rows), Is.EquivalentTo(new[] { TestIds.Of(1) }), "covered");
            Assert.That(PlanAggregation.Touched(rows), Has.Count.EqualTo(3), "touched");
        });
    }

    [TestCase(0, 0, 0d)]
    [TestCase(1, 4, 25d)]
    public void Should_DivideByTheScope_When_CoverageIsAsked(int covered, int scope, double percent) =>
        Assert.That(PlanAggregation.CoveragePercent(covered, scope), Is.EqualTo(percent));

    private static IReadOnlyList<ByConfiguration> ByConfiguration(AggregationPolicy policy) =>
        PlanAggregation.ByConfiguration(
            [
                Row(1, 1, StatusKind.PASSED, 1, configuration: 1),
                Row(2, 1, StatusKind.FAILED, 2, configuration: 2),
                Row(3, 2, StatusKind.PASSED, 1, configuration: 1),
                Row(4, 2, StatusKind.FAILED, 0, configuration: 1),
            ],
            policy,
            scope: 3,
            new Dictionary<Guid, string> { [TestIds.Of(1)] = "Safari", [TestIds.Of(2)] = "Chrome" });

    [TestCase(AggregationPolicy.LATEST)]
    [TestCase(AggregationPolicy.LATEST_PER_CONFIG)]
    public void Should_ResolveEachEnvironmentOnItsOwn_When_ACaseRanInTwo(AggregationPolicy policy) =>
        Assert.That(
            ByConfiguration(policy),
            Is.EqualTo(new[]
            {
                new ByConfiguration("Chrome", new ResultCounts(0, 1, 2, 0, 0, 3)),
                new ByConfiguration("Safari", new ResultCounts(0, 0, 1, 2, 0, 3)),
            }));

    [Test]
    public void Should_NameTheEnvironmentByItsId_When_TheProjectHasNoSuchConfiguration()
    {
        var found = PlanAggregation.ByConfiguration(
            [Row(1, 1, StatusKind.PASSED)], AggregationPolicy.ALL, 1, new Dictionary<Guid, string>());

        Assert.That(found.Single().Configuration, Is.EqualTo(TestIds.Of(1).ToString("D")));
    }

    [Test]
    public void Should_ListEverySuiteOfTheScope_When_SomeHaveNoResultAndSomeCasesAreUnfiled()
    {
        var found = PlanAggregation.BySuite(
            [Scoped(1, suite: 10), Scoped(2), Scoped(3, suite: 20), Scoped(4, suite: 10)],
            [Row(1, 1, StatusKind.PASSED)],
            new HashSet<Guid> { TestIds.Of(1) });

        Assert.That(
            found,
            Is.EqualTo(new[]
            {
                new BySuite(new ResultCounts(0, 0, 1, 1, 0, 2), TestIds.Of(10), "TS-10", "Suite 10"),
                new BySuite(new ResultCounts(0, 0, 1, 0, 0, 1), null, null, null),
                new BySuite(new ResultCounts(0, 0, 1, 0, 0, 1), TestIds.Of(20), "TS-20", "Suite 20"),
            }));
    }

    [Test]
    public void Should_ListTheCasesOwedAVerdict_When_SomeAreCovered()
    {
        var pending = PlanAggregation.NotRun([Scoped(1), Scoped(2, suite: 10)], new HashSet<Guid> { TestIds.Of(1) });

        Assert.That(pending, Is.EqualTo(new[] { new PlanCaseRef(TestIds.Of(2), "TC-2", 2, TestIds.Of(10), "Suite 10", "Case 2") }));
    }
}
