using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The <c>plan_snapshot</c> rollup: current state, so it prunes where <c>suite_run_summary</c> never does. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/PlanSnapshotRefreshTest.java</c>.
/// </summary>
public static class PlanSnapshotRefreshTests
{
    [Category("DotnetOnly")]
    public abstract class SnapshotFixture : DotnetOnlyTest
    {
        protected PlanSnapshotWorld World { get; private set; } = null!;

        protected ReportingRefreshFlow Refresh => new(App);

        protected ReportingProbe Rows => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedThePlan() =>
            World = await new PlanSnapshotSeeder(Seed, new RunProbe(Postgres.OwnerConnectionString)).SeedAsync(Cancellation);

        /// <summary>Acme's row of the plan for a case, on the default configuration.</summary>
        protected Task<PlanSnapshotRow?> SnapshotOf(Guid caseId) =>
            Rows.PlanSnapshotAsync(World.Acme.Company, World.Plan, caseId, World.DefaultConfiguration, Cancellation);
    }

    /// <summary>What every assertion below rests on; it reaches no code under test, so it passes before the port does.</summary>
    public sealed class Fixture : SnapshotFixture
    {
        [Test]
        public async Task Should_HoldACaseRunThreeTimes_When_TheFixtureIsSeeded()
        {
            var verdicts = await Rows.VerdictCountAsync(World.Acme.Company, World.CaseTwice, Cancellation);

            Assert.That(verdicts, Is.EqualTo(3L));
        }

        [Test]
        public async Task Should_HoldARunCaseOutsideTheScope_When_TheFixtureIsSeeded()
        {
            var scopeLines = await Rows.PlanScopeCountAsync(World.Acme.Company, World.Plan, World.CaseOutOfScope, Cancellation);

            Assert.That(scopeLines, Is.Zero);
        }
    }

    public sealed class WhatIsSnapshotted : SnapshotFixture
    {
        [Test]
        public async Task Should_KeepTheLatestResult_When_ACaseRanTwiceOnOneConfiguration()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await SnapshotOf(World.CaseTwice);

            Assert.Multiple(() =>
            {
                Assert.That(row?.StatusKind, Is.EqualTo("PASSED"), "status_kind");
                Assert.That(row?.CountsAsPass, Is.True, "counts_as_pass");
            });
        }

        [Test]
        public async Task Should_KeepOneRowPerConfiguration_When_ConfigurationsDisagree()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await Rows.PlanSnapshotAsync(
                World.Acme.Company, World.Plan, World.CaseTwice, World.SecondConfiguration, Cancellation);

            Assert.That(row?.StatusKind, Is.EqualTo("FAILED"));
        }

        [Test]
        public async Task Should_HaveNoRow_When_AScopedCaseNeverRan()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await SnapshotOf(World.CaseNeverRun);

            Assert.That(row, Is.Null);
        }

        [Test]
        public async Task Should_HaveNoRow_When_TheRunCaseIsOutOfScope()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await SnapshotOf(World.CaseOutOfScope);

            Assert.That(row, Is.Null);
        }

        [Test]
        public async Task Should_CarryTheExecutionItKept_When_Refreshed()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await SnapshotOf(World.CaseTwice);

            Assert.Multiple(() =>
            {
                Assert.That(row?.ExecutedAt, Is.EqualTo(PlanSnapshotSeeder.Late), "executed_at");
                Assert.That(row?.ExecutionId, Is.Not.Null, "execution_id");
            });
        }

        [Test]
        public async Task Should_WriteNoSecondRow_When_RefreshedAgain()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var first = await Rows.PlanSnapshotCountAsync(World.Acme.Company, Cancellation);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var second = await Rows.PlanSnapshotCountAsync(World.Acme.Company, Cancellation);

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public async Task Should_CorrectTheRow_When_AVerdictIsAmended()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var before = await SnapshotOf(World.CaseOnce);
            await Seed.CaseVerdictAmendedAsync(World.Acme.Company, World.Acme.Project, World.CaseOnce, "Failed", Cancellation);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var after = await SnapshotOf(World.CaseOnce);

            Assert.Multiple(() =>
            {
                Assert.That(before?.StatusKind, Is.EqualTo("PASSED"), "before");
                Assert.That(after?.StatusKind, Is.EqualTo("FAILED"), "after");
            });
        }
    }

    public sealed class Prune : SnapshotFixture
    {
        [Test]
        public async Task Should_DropTheRow_When_TheCaseLeavesTheScope()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var before = await SnapshotOf(World.CaseOnce);
            await Seed.PlanScopeCaseRemovedAsync(World.Acme.Company, World.Plan, World.CaseOnce, Cancellation);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var after = await SnapshotOf(World.CaseOnce);

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.Not.Null, "while in scope");
                Assert.That(after, Is.Null, "out of scope");
            });
        }

        [Test]
        public async Task Should_DropTheRow_When_TheCaseIsSoftDeleted()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var before = await SnapshotOf(World.CaseOnce);
            await Seed.SoftDeleteCaseAsync(World.Acme.Company, World.CaseOnce, Cancellation);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var after = await SnapshotOf(World.CaseOnce);

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.Not.Null, "while live");
                Assert.That(after, Is.Null, "deleted");
            });
        }

        [Test]
        public async Task Should_KeepTheSuiteHistory_When_ACaseIsSoftDeleted()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var summaries = await Rows.SuiteSummaryCountAsync(World.Acme.Company, Cancellation);
            await Seed.SoftDeleteCaseAsync(World.Acme.Company, World.CaseOnce, Cancellation);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var after = await Rows.SuiteSummaryCountAsync(World.Acme.Company, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(summaries, Is.Positive, "the fixture produced suite summaries");
                Assert.That(after, Is.EqualTo(summaries), "after the delete");
            });
        }
    }

    public sealed class Isolation : SnapshotFixture
    {
        [Test]
        public async Task Should_SnapshotNothingInAnotherCompany_When_OneCompanyIsRefreshed()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var before = await Rows.PlanSnapshotCountAsync(World.Umbra.Company, Cancellation);

            await Refresh.RollupsAsync(World.Umbra.Company, Cancellation);
            var after = await Rows.PlanSnapshotCountAsync(World.Umbra.Company, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.Zero, "after Acme's refresh");
                Assert.That(after, Is.EqualTo(1L), "after Umbra's own");
            });
        }
    }
}
