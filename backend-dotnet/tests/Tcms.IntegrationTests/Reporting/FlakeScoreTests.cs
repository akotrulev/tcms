using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// <c>case_flake</c>'s derived half: pass/fail alternation within one version and configuration, at the shipped window of
/// 90 days and floor of 4 transitions. Ported from <c>backend/src/test/java/com/tcms/reporting/FlakeScoreTest.java</c>.
/// </summary>
public static class FlakeScoreTests
{
    [Category("DotnetOnly")]
    public abstract class FlakeFixture : DotnetOnlyTest
    {
        protected FlakeScoreWorld World { get; private set; } = null!;

        protected ReportingRefreshFlow Refresh => new(App);

        protected ReportingProbe Rows => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedTheHistory() =>
            World = await new FlakeScoreSeeder(Seed, App.Time.GetUtcNow()).SeedAsync(Cancellation);
    }

    public sealed class Score : FlakeFixture
    {
        [Test]
        public async Task Should_ScoreOne_When_TheCaseAlternatesEveryRun()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Flapper, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake?.Score, Is.EqualTo(1.0000m), "flake_score");
                Assert.That(flake?.Transitions, Is.EqualTo(9), "transitions");
                Assert.That(flake?.Alternations, Is.EqualTo(9), "alternations");
            });
        }

        [Test]
        public async Task Should_ScoreZeroRatherThanNull_When_TheCaseAlwaysPasses()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Stable, Cancellation);

            Assert.That(flake?.Score, Is.EqualTo(0.0000m));
        }

        [Test]
        public async Task Should_KeepTheCountsAndNoScore_When_BelowTheEvidenceFloor()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Thin, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake?.Score, Is.Null, "flake_score");
                Assert.That(flake?.Executions, Is.EqualTo(3), "executions");
                Assert.That(flake?.Transitions, Is.EqualTo(2), "transitions");
                Assert.That(flake?.Alternations, Is.EqualTo(2), "alternations");
            });
        }

        [Test]
        public async Task Should_WriteARowOfZeroesAndNoScore_When_TheCaseNeverRan()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Untouched, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake, Is.Not.Null, "row");
                Assert.That(flake?.Score, Is.Null, "flake_score");
                Assert.That(flake?.Executions, Is.Zero, "executions");
                Assert.That(flake?.Transitions, Is.Zero, "transitions");
            });
        }

        [Test]
        public async Task Should_WriteNoRow_When_TheCaseIsSoftDeleted()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Removed, Cancellation);

            Assert.That(flake, Is.Null);
        }
    }

    public sealed class Cells : FlakeFixture
    {
        [Test]
        public async Task Should_NotCountTheChange_When_ItIsBetweenVersions()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Edited, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake?.Score, Is.EqualTo(0.0000m), "flake_score");
                Assert.That(flake?.Cells, Is.EqualTo(2), "cells");
                Assert.That(flake?.Transitions, Is.EqualTo(8), "transitions");
            });
        }

        [Test]
        public async Task Should_NotCountTheDifference_When_ItIsBetweenConfigurations()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.BrowserSpecific, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake?.Score, Is.EqualTo(0.0000m), "flake_score");
                Assert.That(flake?.Cells, Is.EqualTo(2), "cells");
                Assert.That(flake?.Executions, Is.EqualTo(20), "executions");
            });
        }

        [Test]
        public async Task Should_KeepItOutOfTheSequence_When_ARetestStatusCountsAsAPass()
        {
            await Seed.CaseStatusAsync(
                World.Acme.Company,
                World.Acme.Project,
                new CaseStatusRow("Passed with known issues", "RETEST", "#4d7c5f", true, true, 99),
                Cancellation);
            await Seed.CaseVerdictReplacedAsync(
                World.Acme.Company, World.Acme.Project, World.Interrupted, "Blocked", "Passed with known issues", Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Interrupted, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake?.Executions, Is.EqualTo(5), "executions");
                Assert.That(flake?.Score, Is.EqualTo(0.0000m), "flake_score");
            });
        }

        [Test]
        public async Task Should_NotCountAnAlternation_When_ABlockedRunFallsBetweenTwoPasses()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Interrupted, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake?.Score, Is.EqualTo(0.0000m), "flake_score");
                Assert.That(flake?.Executions, Is.EqualTo(5), "executions");
                Assert.That(flake?.Transitions, Is.EqualTo(4), "transitions");
            });
        }
    }

    public sealed class Window : FlakeFixture
    {
        [Test]
        public async Task Should_DropTheScore_When_TheHistoryIsOlderThanTheWindow()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var before = await Rows.FlakeAsync(World.Acme.Company, World.Flapper, Cancellation);
            await Seed.CaseHistoryMovedAsync(World.Acme.Company, World.Flapper, World.Base.AddDays(-400), Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var after = await Rows.FlakeAsync(World.Acme.Company, World.Flapper, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before?.Score, Is.EqualTo(1.0000m), "flake_score before");
                Assert.That(after?.Score, Is.Null, "flake_score");
                Assert.That(after?.Executions, Is.Zero, "executions");
            });
        }

        [Test]
        public async Task Should_ChangeNothing_When_RefreshedAgain()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var first = await Rows.FlakeAsync(World.Acme.Company, World.Flapper, Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var second = await Rows.FlakeAsync(World.Acme.Company, World.Flapper, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(second?.Score, Is.EqualTo(first?.Score), "flake_score");
                Assert.That(second?.LastAlternationAt, Is.EqualTo(first?.LastAlternationAt), "last_alternation_at");
            });
        }

        [Test]
        public async Task Should_WriteNothingInAnotherCompany_When_OneCompanyIsScored()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var before = await Rows.FlakeAsync(World.Umbra.Company, World.Foreign, Cancellation);

            await Refresh.FactsAsync(World.Umbra.Company, Cancellation);
            var after = await Rows.FlakeAsync(World.Umbra.Company, World.Foreign, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.Null, "after Acme's refresh");
                Assert.That(after, Is.Not.Null, "after Umbra's own");
            });
        }

        [Test]
        public async Task Should_StampComputedAtWithTheClock_When_TheCaseHasNoEvidence()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Untouched, Cancellation);

            Assert.That(flake?.ComputedAt, Is.EqualTo(App.Time.GetUtcNow()));
        }
    }

    public sealed class Boundaries : FlakeFixture
    {
        [Test]
        public async Task Should_KeepTheQuarantine_When_Recomputed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Seed.CaseQuarantinedAsync(
                World.Acme.Company, World.Flapper, World.Quarantiner, "Flaky on the payment gateway stub", Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Flapper, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake?.Quarantined, Is.True, "quarantined");
                Assert.That(flake?.QuarantineReason, Is.EqualTo("Flaky on the payment gateway stub"), "quarantine_reason");
                Assert.That(flake?.Score, Is.EqualTo(1.0000m), "flake_score");
            });
        }

        [Test]
        public async Task Should_WriteTheHealthRowToo_When_TheScoreIsComputed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var flake = await Rows.FlakeAsync(World.Acme.Company, World.Flapper, Cancellation);
            var health = await new CaseHealthProbe(Postgres.OwnerConnectionString)
                .HasRowAsync(World.Acme.Company, World.Flapper, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(flake, Is.Not.Null, "case_flake row");
                Assert.That(health, Is.True, "case_health row");
            });
        }
    }
}
