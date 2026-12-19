using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// <c>case_health.failing_repeatedly</c>, the first signal derived from the fact log, at the shipped window of 3.
/// Ported from <c>backend/src/test/java/com/tcms/reporting/FailingRepeatedlyTest.java</c>.
/// </summary>
public static class FailingRepeatedlyTests
{
    private const string ReportingOwned = "failing_repeatedly";

    [Category("DotnetOnly")]
    public abstract class SignalFixture : DotnetOnlyTest
    {
        protected FailingRepeatedlyWorld World { get; private set; } = null!;

        protected ReportingRefreshFlow Refresh => new(App);

        /// <summary><c>repository</c>'s recompute, the other live writer of a health row.</summary>
        protected CaseHealthFlow Recompute => new(App);

        protected CaseHealthProbe Rows => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedTheHistory() => World = await new FailingRepeatedlySeeder(Seed).SeedAsync(Cancellation);
    }

    public sealed class Meaning : SignalFixture
    {
        [Test]
        public async Task Should_RaiseTheSignal_When_TheWholeWindowFailed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var signals = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            Assert.That(signals, Is.EqualTo(new[] { ReportingOwned }));
        }

        [Test]
        public async Task Should_NotRaiseTheSignal_When_TheHistoryIsShorterThanTheWindow()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var signals = await Rows.SignalsAsync(World.Acme.Company, World.Twice, Cancellation);

            Assert.That(signals, Is.Empty);
        }

        [Test]
        public async Task Should_NotRaiseTheSignal_When_TheNewestResultPassed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var signals = await Rows.SignalsAsync(World.Acme.Company, World.Recovered, Cancellation);

            Assert.That(signals, Is.Empty);
        }

        [Test]
        public async Task Should_RaiseTheSignal_When_OnlyAResultOlderThanTheWindowPassed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var signals = await Rows.SignalsAsync(World.Acme.Company, World.Deep, Cancellation);

            Assert.That(signals, Is.EqualTo(new[] { ReportingOwned }));
        }

        [Test]
        public async Task Should_NotRaiseTheSignal_When_EveryResultInTheWindowIsBlocked()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var signals = await Rows.SignalsAsync(World.Acme.Company, World.Blocked, Cancellation);

            Assert.That(signals, Is.Empty);
        }

        [Test]
        public async Task Should_WriteARowWithNoSignal_When_TheCaseNeverRan()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var exists = await Rows.HasRowAsync(World.Acme.Company, World.Untouched, Cancellation);
            var signals = await Rows.SignalsAsync(World.Acme.Company, World.Untouched, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(exists, Is.True, "row");
                Assert.That(signals, Is.Empty, "signals");
            });
        }

        [Test]
        public async Task Should_WriteNoRow_When_TheCaseIsSoftDeleted()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var exists = await Rows.HasRowAsync(World.Acme.Company, World.Removed, Cancellation);

            Assert.That(exists, Is.False);
        }
    }

    public sealed class Boundaries : SignalFixture
    {
        [Test]
        public async Task Should_KeepRepositorysColumns_When_ReportingRefreshesAgain()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Rows.SetSignalAsync(World.Acme.Company, World.Thrice, "never_executed", true, Cancellation);
            await Rows.SetSignalAsync(World.Acme.Company, World.Thrice, "long_unexecuted", true, Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var signals = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            Assert.That(signals, Is.EquivalentTo(new[] { "never_executed", "long_unexecuted", ReportingOwned }));
        }

        [Test]
        public async Task Should_TakeTheSignalBack_When_TheCaseStartsPassing()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var before = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);
            await Seed.ResultAsync(
                World.Acme.Company,
                World.Acme.Project,
                new ResultRow(World.Runs[0], World.Thrice, "Passed", FailingRepeatedlySeeder.Base.AddDays(10)),
                Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var after = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.EqualTo(new[] { ReportingOwned }), "before the pass");
                Assert.That(after, Is.Empty, "after the pass");
            });
        }

        [Test]
        public async Task Should_ChangeNothing_When_RefreshedAgain()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var first = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var second = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public async Task Should_WriteNothingInAnotherCompany_When_OneCompanyIsRefreshed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var before = await Rows.HasRowAsync(World.Umbra.Company, World.Foreign, Cancellation);

            await Refresh.FactsAsync(World.Umbra.Company, Cancellation);
            var after = await Rows.HasRowAsync(World.Umbra.Company, World.Foreign, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.False, "after Acme's refresh");
                Assert.That(after, Is.True, "after Umbra's own");
            });
        }

        [Test]
        public async Task Should_StampComputedAtWithTheClock_When_Refreshed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var computedAt = await Rows.ComputedAtAsync(World.Acme.Company, World.Untouched, Cancellation);

            Assert.That(computedAt, Is.EqualTo(App.Time.GetUtcNow()));
        }
    }

    /// <summary>
    /// Both writers of a health row run for real, in both orders, with no signal set by hand. <c>Thrice</c>'s failures are
    /// months old, so it raises this module's column and some of <c>repository</c>'s.
    /// </summary>
    public sealed class LiveWriters : SignalFixture
    {
        [Test]
        public async Task Should_RaiseASignalTheOtherCannot_When_EachWriterRuns()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var alone = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            await Recompute.RecomputeAsync(World.Acme.Company, Cancellation);
            var both = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(alone, Is.EqualTo(new[] { ReportingOwned }), "reporting alone");
                Assert.That(both.Where(signal => signal != ReportingOwned), Is.Not.Empty, "repository's own");
            });
        }

        [Test]
        public async Task Should_KeepFailingRepeatedly_When_RepositoryRecomputesAfterReporting()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Recompute.RecomputeAsync(World.Acme.Company, Cancellation);

            var signals = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            Assert.That(signals, Does.Contain(ReportingOwned));
        }

        [Test]
        public async Task Should_KeepRepositorysSignals_When_ReportingRefreshesAfterRepository()
        {
            await Recompute.RecomputeAsync(World.Acme.Company, Cancellation);
            var before = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var after = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            Assert.That(
                after.Where(signal => signal != ReportingOwned),
                Is.EquivalentTo(before.Where(signal => signal != ReportingOwned)));
        }

        [Test]
        public async Task Should_Converge_When_BothWritersRunAgainAndAgain()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Recompute.RecomputeAsync(World.Acme.Company, Cancellation);
            var settled = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Recompute.RecomputeAsync(World.Acme.Company, Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var after = await Rows.SignalsAsync(World.Acme.Company, World.Thrice, Cancellation);

            Assert.That(after, Is.EquivalentTo(settled));
        }
    }
}
