using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The <c>suite_run_summary</c> rollup: the counts freeze what the suite held when the run happened. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/SuiteRunSummaryRefreshTest.java</c>.
/// </summary>
/// <remarks>The instance-scope refusal is added to the Java's (plan 031 §5).</remarks>
public static class SuiteRunSummaryRefreshTests
{
    [Category("DotnetOnly")]
    public abstract class SummaryFixture : DotnetOnlyTest
    {
        protected SuiteSummaryWorld World { get; private set; } = null!;

        protected ReportingRefreshFlow Refresh => new(App);

        protected ReportingProbe Rows => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedTheRun() => World = await new SuiteSummarySeeder(Seed).SeedAsync(Cancellation);

        protected Task<SuiteSummaryRow> SummaryOf(Guid suiteId) =>
            Rows.SuiteSummaryAsync(World.Acme.Company, World.Run, suiteId, Cancellation);
    }

    /// <summary>What every assertion below rests on; it reaches no code under test, so it passes before the port does.</summary>
    public sealed class Fixture : SummaryFixture
    {
        [Test]
        public async Task Should_FileNoCaseInTheTagDefinedSuite_When_TheFixtureIsSeeded()
        {
            var filed = await Rows.FiledCountAsync(World.Acme.Company, World.TaggedSuite, Cancellation);
            var rules = await Rows.TagRuleCountAsync(World.Acme.Company, World.TaggedSuite, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(filed, Is.Zero, "filed cases");
                Assert.That(rules, Is.EqualTo(1L), "tag rules");
            });
        }
    }

    public sealed class WhatIsSummarised : SummaryFixture
    {
        [Test]
        public async Task Should_SummariseATagDefinedSuite_When_ItsCasesRan()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await SummaryOf(World.TaggedSuite);

            Assert.Multiple(() =>
            {
                Assert.That(row.Passed, Is.EqualTo(2), "passed");
                Assert.That(row.Failed, Is.EqualTo(1), "failed");
                Assert.That(row.Total, Is.EqualTo(3), "total");
            });
        }

        [Test]
        public async Task Should_SummariseAFiledSuite_When_ItsCasesRan()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await SummaryOf(World.FiledSuite);

            Assert.Multiple(() =>
            {
                Assert.That(row.Passed, Is.EqualTo(1), "passed");
                Assert.That(row.Total, Is.EqualTo(2), "total");
            });
        }

        [Test]
        public async Task Should_CountItAsNotRun_When_AnExecutionHasNoVerdict()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await SummaryOf(World.FiledSuite);

            Assert.Multiple(() =>
            {
                Assert.That(row.NotRun, Is.EqualTo(1), "not_run");
                Assert.That(row.Total, Is.EqualTo(2), "total");
            });
        }

        [Test]
        public async Task Should_CarrySuiteVersionOne_When_TheSuiteHasNoVersionRow()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var row = await SummaryOf(World.TaggedSuite);

            Assert.That(row.SuiteVersionNo, Is.EqualTo(1));
        }

        [Test]
        public async Task Should_WriteNoSecondRow_When_RefreshedAgain()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var first = await Rows.SuiteSummaryCountAsync(World.Acme.Company, Cancellation);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var second = await Rows.SuiteSummaryCountAsync(World.Acme.Company, Cancellation);

            Assert.That(second, Is.EqualTo(first));
        }
    }

    public sealed class Freeze : SummaryFixture
    {
        [Test]
        public async Task Should_KeepWhatTheRunCovered_When_ACaseIsTaggedLater()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var before = await SummaryOf(World.TaggedSuite);
            await Seed.CaseTagAsync(World.Acme.Company, World.CaseFourth, "smoke", Cancellation);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var after = await SummaryOf(World.TaggedSuite);
            var membership = await Rows.MembershipSnapshotAsync(
                World.Acme.Company, World.Run, World.TaggedSuite, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before.Total, Is.EqualTo(3), "total before the tag");
                Assert.That(after.Total, Is.EqualTo(3), "total after the tag");
                Assert.That(membership, Does.Not.Contain(World.CaseFourth), "membership_snapshot");
            });
        }

        [Test]
        public async Task Should_CorrectTheCounts_When_AVerdictIsAmended()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var before = await SummaryOf(World.TaggedSuite);
            await Seed.CaseVerdictAmendedAsync(World.Acme.Company, World.Acme.Project, World.CaseFail, "Passed", Cancellation);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var after = await SummaryOf(World.TaggedSuite);

            Assert.Multiple(() =>
            {
                Assert.That(before.Failed, Is.EqualTo(1), "failed before");
                Assert.That(after.Passed, Is.EqualTo(3), "passed");
                Assert.That(after.Failed, Is.Zero, "failed");
                Assert.That(after.Total, Is.EqualTo(3), "total");
            });
        }

        [Test]
        public async Task Should_LeaveUpdatedAtAlone_When_NothingChanged()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var first = await SummaryOf(World.TaggedSuite);

            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var second = await SummaryOf(World.TaggedSuite);

            Assert.That(second.UpdatedAt, Is.EqualTo(first.UpdatedAt));
        }
    }

    public sealed class Agreement : SummaryFixture
    {
        [Test]
        public async Task Should_FreezeTheRepositorysUnionBoundedByTheRun_When_Refreshed()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);

            var frozen = await Rows.MembershipSnapshotAsync(World.Acme.Company, World.Run, World.TaggedSuite, Cancellation);
            var union = await new ReportingReadFlow(App, World.Acme.Company, Cancellation)
                .SuiteUnionAsync(World.Acme.Project, World.TaggedSuite);

            Assert.Multiple(() =>
            {
                Assert.That(
                    frozen, Is.EquivalentTo(new[] { World.CasePassA, World.CasePassB, World.CaseFail }), "membership_snapshot");
                Assert.That(
                    union, Is.EquivalentTo(new[] { World.CasePassA, World.CasePassB, World.CaseFail }), "the repository's union");
            });
        }
    }

    public sealed class Isolation : SummaryFixture
    {
        [Test]
        public async Task Should_SummariseNothingInAnotherCompany_When_OneCompanyIsRefreshed()
        {
            await Refresh.RollupsAsync(World.Acme.Company, Cancellation);
            var before = await Rows.SuiteSummaryCountAsync(World.Umbra.Company, Cancellation);

            await Refresh.RollupsAsync(World.Umbra.Company, Cancellation);
            var after = await Rows.SuiteSummaryCountAsync(World.Umbra.Company, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.Zero, "after Acme's refresh");
                Assert.That(after, Is.EqualTo(1L), "after Umbra's own");
            });
        }

        [Test]
        public void Should_Refuse_When_NoCompanyIsSet() =>
            Assert.ThrowsAsync<CompanyContextMissingException>(() => Refresh.RollupsWithNoCompanyAsync(Cancellation));

        [Test]
        public void Should_Refuse_When_TheScopeIsTheInstance() =>
            Assert.ThrowsAsync<CompanyContextMissingException>(() => Refresh.RollupsInTheInstanceScopeAsync(Cancellation));
    }
}
