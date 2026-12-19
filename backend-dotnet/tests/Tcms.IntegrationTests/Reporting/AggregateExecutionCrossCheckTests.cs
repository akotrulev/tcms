using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The aggregate execution report and the plan page agree on recorded executions, policy by policy: the two resolve one rule
/// twice, over different tables, so their counts are compared with each other and never with literals. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/AggregateExecutionCrossCheckTest.java</c>.
/// </summary>
public static class AggregateExecutionCrossCheckTests
{
    [Category("DotnetOnly")]
    public abstract class CrossCheckFixture : DotnetOnlyTest
    {
        protected AggregateCrossCheckWorld World { get; private set; } = null!;

        protected ReportComputationFlow Reports => new(App, World.Acme, Cancellation);

        protected PlanStandingFlow PlanPage => new(App, World, Cancellation);

        protected ReportingRefreshFlow Refresh => new(App);

        [SetUp]
        public async Task SeedThePlan()
        {
            World = await new AggregateCrossCheckSeeder(Seed).SeedAsync(Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
        }
    }

    public sealed class Fixture : CrossCheckFixture
    {
        [Test]
        public async Task Should_GiveADifferentPictureUnderEachPolicy_When_Seeded()
        {
            var latest = await Reports.AggregateAsync($$"""{"planIds":["{{World.Plan}}"],"policy":"LATEST"}""");
            var worst = await Reports.AggregateAsync($$"""{"planIds":["{{World.Plan}}"],"policy":"WORST"}""");
            var perConfiguration = await Reports.AggregateAsync(
                $$"""{"planIds":["{{World.Plan}}"],"policy":"LATEST_PER_CONFIG"}""");
            var all = await Reports.AggregateAsync($$"""{"planIds":["{{World.Plan}}"],"policy":"ALL"}""");

            Assert.Multiple(() =>
            {
                Assert.That(latest.CountsByLabel("Results"), Is.Not.EqualTo(worst.CountsByLabel("Results")), "LATEST vs WORST");
                Assert.That(all.CountsByLabel("Results"), Is.Not.EqualTo(latest.CountsByLabel("Results")), "ALL vs LATEST");
                Assert.That(all.CountsByLabel("Results"), Is.Not.EqualTo(worst.CountsByLabel("Results")), "ALL vs WORST");
                Assert.That(
                    perConfiguration.CountsByLabel("Results"), Is.Not.EqualTo(all.CountsByLabel("Results")),
                    "LATEST_PER_CONFIG vs ALL");
                Assert.That(all.CountsByLabel("Results").Values.Sum(), Is.EqualTo(8), "ALL: one row per execution");
                Assert.That(latest.CountsByLabel("Results").Values.Sum(), Is.EqualTo(5), "LATEST: one row per case");
            });
        }

        [Test]
        public async Task Should_AgreeWithThePlanPageOnRecordedExecutions_When_ComputedUnderThePolicy(
            [Values] AggregationPolicy policy)
        {
            var plan = await PlanPage.StatisticsAsync(policy);

            var model = await Reports.AggregateAsync($$"""{"planIds":["{{World.Plan}}"],"policy":"{{policy}}"}""");

            var reported = model.CountsByLabel("Results");
            Assert.Multiple(() =>
            {
                Assert.That(reported.GetValueOrDefault("PASSED"), Is.EqualTo(plan.Counts.Passed), "passed");
                Assert.That(reported.GetValueOrDefault("FAILED"), Is.EqualTo(plan.Counts.Failed), "failed");
                Assert.That(reported.GetValueOrDefault("BLOCKED"), Is.EqualTo(plan.Counts.Blocked), "blocked");
                Assert.That(reported.GetValueOrDefault("SKIPPED"), Is.EqualTo(plan.Counts.Skipped), "skipped");
                Assert.That(
                    reported.GetValueOrDefault("UNTESTED") + reported.GetValueOrDefault("RETEST")
                    + reported.GetValueOrDefault("WIP"),
                    Is.EqualTo(plan.Counts.NotRun),
                    "not run");
            });
        }
    }

    public sealed class Ladder : DotnetOnlyTest
    {
        [Test]
        public async Task Should_RankEveryStatusKind_When_OrderingBySeverity()
        {
            var reports = new ReportComputationFlow(App, new ReportingProject(Ids.NewId(), Ids.NewId()), Cancellation);

            var ladder = await reports.WorstFirstAsync();

            Assert.That(ladder, Is.EquivalentTo(Enum.GetValues<StatusKind>()));
        }
    }

    public sealed class Asymmetries : CrossCheckFixture
    {
        [Test]
        public async Task Should_CountAsNotRunOnlyOnThePlanPage_When_AnExecutionHasNoResult()
        {
            var before = await Reports.AggregateAsync($$"""{"planIds":["{{World.Plan}}"],"policy":"LATEST"}""");
            await new AggregateCrossCheckSeeder(Seed).AddUnrecordedExecutionAsync(World, Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var plan = await PlanPage.StatisticsAsync(AggregationPolicy.LATEST);
            var after = await Reports.AggregateAsync($$"""{"planIds":["{{World.Plan}}"],"policy":"LATEST"}""");

            Assert.Multiple(() =>
            {
                Assert.That(plan.Counts.NotRun, Is.EqualTo(1), "the plan page");
                Assert.That(after.CountsByLabel("Results"), Is.EqualTo(before.CountsByLabel("Results")), "the report");
            });
        }

        [Test]
        public async Task Should_NameItsDenominator_When_Computed()
        {
            var model = await Reports.AggregateAsync($$"""{"planIds":["{{World.Plan}}"],"policy":"LATEST"}""");

            Assert.Multiple(() =>
            {
                Assert.That(model.Metadata.Select(entry => entry.Label), Does.Contain("Contributing executions"));
                Assert.That(model.Metadata.Select(entry => entry.Label), Does.Contain("Distinct cases"));
                Assert.That(model.Value("Pass rate (of contributing executions)"), Is.Not.Empty);
                Assert.That(
                    model.NarrativeOf("Results"), Does.Contain("Cases with no recorded result do not appear here at all"));
            });
        }
    }
}
