using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// The rollup path and the live path must produce the same numbers. Ported from
/// <c>backend/src/test/java/com/tcms/execution/RollupAgreementTest.java</c>.
/// </summary>
/// <remarks>
/// <para>Written as an equality between two computations over one fixture, not as expected figures. The live <c>LATEST</c> can only be
/// observed before the rollup was ever refreshed, so each comparison reads, ticks and reads again. The fixture is asserted to
/// discriminate first (<see cref="RollupSeeder"/>).</para>
/// <para><c>Awaits-031</c>: the refresh is <c>reporting</c>'s, reached through <see cref="ReportingRollupBinding"/>, which plan 031
/// binds; the reads are plan 028 B7's.</para>
/// </remarks>
public static class RollupAgreementTests
{
    [Category("DotnetOnly")]
    [Category("Awaits-031")]
    public abstract class RollupFixture : DotnetOnlyTest
    {
        protected RollupWorld World { get; private set; } = null!;

        protected RollupSeeder Seeder { get; private set; } = null!;

        protected RollupFlow Rollups { get; private set; } = null!;

        protected RollupProbe Rows => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedThePlan()
        {
            Seeder = new RollupSeeder(Seed, new RunProbe(Postgres.OwnerConnectionString));
            World = await Seeder.SeedAsync(Cancellation);
            Rollups = new RollupFlow(App, World, Cancellation);
        }
    }

    public sealed class Agreement : RollupFixture
    {
        [Test]
        public async Task Should_DiscriminateLatestFromWorstAndTheUnionFromTheFiledArm_When_TheFixtureIsSeeded()
        {
            var verdicts = await Rows.VerdictCountAsync(World.Company, World.RecoveredCase, Cancellation);
            var filed = await Rows.FiledCountAsync(World.Company, World.TaggedSuite, Cancellation);

            var latest = await Rollups.PlanAsync(AggregationPolicy.LATEST);
            var worst = await Rollups.PlanAsync(AggregationPolicy.WORST);

            Assert.Multiple(() =>
            {
                Assert.That(verdicts, Is.EqualTo(2L), "failed early, passed late");
                Assert.That(filed, Is.Zero, "a suite defined by a tag rule alone");
                Assert.That(latest.Counts.Passed, Is.EqualTo(2), "LATEST passed");
                Assert.That(worst.Counts.Passed, Is.EqualTo(1), "WORST passed");
                Assert.That(latest.Counts.Total, Is.EqualTo(4), "total");
            });
        }

        [TestCase(AggregationPolicy.LATEST)]
        [TestCase(AggregationPolicy.LATEST_PER_CONFIG)]
        public async Task Should_AnswerWhatTheLivePathAnswered_When_TheRollupServesThePlan(AggregationPolicy policy)
        {
            var live = await Rollups.PlanAsync(policy);
            await Rollups.RefreshAsync();

            var rolled = await Rollups.PlanAsync(policy);

            Assert.Multiple(() =>
            {
                Assert.That(live.ComputedAt, Is.Null, "no rollup existed yet");
                Assert.That(rolled.ComputedAt, Is.Not.Null, "and now it does");
                Assert.That(rolled.Counts, Is.EqualTo(live.Counts), "counts");
                Assert.That(rolled.CoveragePercent, Is.EqualTo(live.CoveragePercent), "coveragePercent");
                Assert.That(rolled.LatestExecutionAt, Is.EqualTo(live.LatestExecutionAt), "latestExecutionAt");
                Assert.That(rolled.Stale, Is.EqualTo(live.Stale), "stale");
                Assert.That(rolled.ByConfiguration, Is.EqualTo(live.ByConfiguration), "byConfiguration");
                Assert.That(rolled.BySuite, Is.EqualTo(live.BySuite), "bySuite");
                Assert.That(rolled.NotRun, Is.EqualTo(live.NotRun), "notRun");
                Assert.That(rolled.ExitCriteria, Is.EqualTo(live.ExitCriteria), "exitCriteria");
                Assert.That(
                    rolled.Blockers.Select(blocker => blocker.Id),
                    Is.EquivalentTo(live.Blockers.Select(blocker => blocker.Id)),
                    "blockers");
            });
        }

        [Test]
        public async Task Should_PlotTheSameTrend_When_ItComesFromTheFactLog()
        {
            var live = await Rollups.PlanAsync(AggregationPolicy.LATEST);
            await Rollups.RefreshAsync();

            var rolled = await Rollups.PlanAsync(AggregationPolicy.LATEST);

            Assert.Multiple(() =>
            {
                Assert.That(rolled.Trend, Is.Not.Empty, "two runs recorded results");
                Assert.That(rolled.Trend, Is.EqualTo(live.Trend), "trend");
            });
        }

        [TestCase(AggregationPolicy.WORST)]
        [TestCase(AggregationPolicy.ALL)]
        public async Task Should_StayLiveAndSaySo_When_ThePolicyNeedsEveryExecution(AggregationPolicy policy)
        {
            await Rollups.RefreshAsync();

            var statistics = await Rollups.PlanAsync(policy);

            Assert.That(statistics.ComputedAt, Is.Null);
        }

        [Test]
        public async Task Should_FallBackToLive_When_TheRollupIsCold()
        {
            var cold = await Rollups.PlanAsync(AggregationPolicy.LATEST);

            Assert.Multiple(() =>
            {
                Assert.That(cold.Counts.Passed, Is.EqualTo(2), "two cases passed and no tick has run");
                Assert.That(cold.ComputedAt, Is.Null, "served live");
            });
        }

        [Test]
        public async Task Should_FallBackToLive_When_AResultWasRecordedSinceTheTick()
        {
            await Rollups.RefreshAsync();
            var rolled = await Rollups.PlanAsync(AggregationPolicy.LATEST);
            await Seeder.ExecutionAsync(
                World, World.LateRun, World.PlannedCase, World.Passed, RollupSeeder.Late.AddSeconds(60), Cancellation);

            var after = await Rollups.PlanAsync(AggregationPolicy.LATEST);

            Assert.Multiple(() =>
            {
                Assert.That(rolled.ComputedAt, Is.Not.Null, "the tick had written the rollup");
                Assert.That(after.Counts.Passed, Is.EqualTo(3), "the result just recorded is counted");
                Assert.That(after.ComputedAt, Is.Null, "served live");
            });
        }

        [Test]
        public async Task Should_AnswerWhatTheLivePathAnswered_When_TheRollupServesTheSuiteHistory()
        {
            var live = await Rollups.SuiteAsync(World.TaggedSuite);
            await Rollups.RefreshAsync();

            var rolled = await Rollups.SuiteAsync(World.TaggedSuite);

            Assert.Multiple(() =>
            {
                Assert.That(live.ComputedAt, Is.Null, "no rollup existed yet");
                Assert.That(live.Entries, Is.Not.Empty, "the tag-defined suite has history");
                Assert.That(rolled.ComputedAt, Is.Not.Null, "and now it does");
                Assert.That(rolled.Entries, Is.EqualTo(live.Entries), "entries");
            });
        }

        [Test]
        public async Task Should_ShowTheRun_When_ItIsNewerThanTheRollup()
        {
            await Rollups.RefreshAsync();
            var before = await Rollups.SuiteAsync(World.TaggedSuite);
            var lateRun = await Seeder.RunAsync(World.Company, World.Project, World.Plan, 9, Cancellation);
            await Seeder.ExecutionAsync(
                World, lateRun, World.TaggedCase, World.Failed, RollupSeeder.Late.AddSeconds(3600), Cancellation);

            var after = await Rollups.SuiteAsync(World.TaggedSuite);

            Assert.Multiple(() =>
            {
                Assert.That(before.Entries, Has.Count.EqualTo(2), "entries before");
                Assert.That(after.Entries, Has.Count.EqualTo(3), "no tick has run since; the run is visible anyway");
            });
        }
    }

    /// <summary>
    /// The freshness line over rows of two different ages: one tick stamps every row alike, so the minimum and the maximum would be
    /// one number. The rows are stamped by SQL, an hour apart.
    /// </summary>
    public sealed class TwoInstants : RollupFixture
    {
        private static readonly DateTimeOffset Older = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

        private static readonly DateTimeOffset Newer = new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);

        [Test]
        public async Task Should_ReportTheStalestRow_When_SuiteHistoryRowsDifferInAge()
        {
            await Rollups.RefreshAsync();
            await Seed.RollupUpdatedAtAsync(World.Company, RollupTable.SuiteRunSummary, Older, Newer, Cancellation);
            var rows = await Rows.RowCountAsync(World.Company, RollupTable.SuiteRunSummary, Cancellation);

            var history = await Rollups.SuiteAsync(World.TaggedSuite);

            Assert.Multiple(() =>
            {
                Assert.That(rows, Is.GreaterThanOrEqualTo(2L), "the control: with one row this cannot fail");
                Assert.That(history.ComputedAt, Is.EqualTo(Older), "nothing here is older than this");
            });
        }

        [Test]
        public async Task Should_ReportTheStalestRow_When_PlanSnapshotRowsDifferInAge()
        {
            await Rollups.RefreshAsync();
            await Seed.RollupUpdatedAtAsync(World.Company, RollupTable.PlanSnapshot, Older, Newer, Cancellation);
            var rows = await Rows.RowCountAsync(World.Company, RollupTable.PlanSnapshot, Cancellation);

            var statistics = await Rollups.PlanAsync(AggregationPolicy.LATEST);

            Assert.Multiple(() =>
            {
                Assert.That(rows, Is.GreaterThanOrEqualTo(2L), "the control: with one row this cannot fail");
                Assert.That(statistics.ComputedAt, Is.EqualTo(Older));
            });
        }
    }
}
