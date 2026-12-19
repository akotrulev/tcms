using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The <c>execution_fact</c> projection. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/ExecutionFactRefreshTest.java</c>.
/// </summary>
/// <remarks>
/// The instance-scope refusal is added to the Java's: it is the .NET form of the silent refresh that writes nothing
/// (plan 031 §5).
/// </remarks>
public static class ExecutionFactRefreshTests
{
    [Category("DotnetOnly")]
    public abstract class FactFixture : DotnetOnlyTest
    {
        protected FactRefreshWorld World { get; private set; } = null!;

        protected ReportingRefreshFlow Refresh => new(App);

        protected ReportingProbe Rows => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedTheExecutions() => World = await new FactRefreshSeeder(Seed).SeedAsync(Cancellation);
    }

    public sealed class WhatIsProjected : FactFixture
    {
        [Test]
        public async Task Should_WriteOneFactPerRecordedExecution_When_Refreshed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var cases = await Rows.FactCaseIdsAsync(World.Acme.Company, Cancellation);

            Assert.That(cases, Is.EquivalentTo(new[] { World.Rich, World.Moved, World.Amended, World.Removed, World.Unfiled }));
        }

        [Test]
        public async Task Should_ProjectTheFactWithNoSuite_When_TheCaseIsFiledNowhere()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var fact = await Rows.FactAsync(World.Acme.Company, World.Unfiled, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(fact.StatusKind, Is.EqualTo("PASSED"), "status_kind");
                Assert.That(fact.SuiteId, Is.Null, "suite_id");
                Assert.That(fact.SuitePath, Is.Null, "suite_path");
            });
        }

        [Test]
        public async Task Should_LeaveOutAnExecutionWithNoResult_When_RefreshedTwice()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var cases = await Rows.FactCaseIdsAsync(World.Acme.Company, Cancellation);

            Assert.That(cases, Does.Not.Contain(World.Planned));
        }

        [Test]
        public async Task Should_KeepTheFact_When_TheCaseIsSoftDeleted()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Seed.SoftDeleteCaseAsync(World.Acme.Company, World.Removed, Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var cases = await Rows.FactCaseIdsAsync(World.Acme.Company, Cancellation);

            Assert.That(cases, Does.Contain(World.Removed));
        }

        [Test]
        public async Task Should_WriteNoSecondRow_When_RefreshedAgain()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var first = await Rows.FactCaseIdsAsync(World.Acme.Company, Cancellation);

            var touched = await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var second = await Rows.FactCaseIdsAsync(World.Acme.Company, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(second, Is.EquivalentTo(first), "case ids");
                Assert.That(touched, Is.EqualTo(5), "rows the upsert reports");
            });
        }
    }

    public sealed class Columns : FactFixture
    {
        [Test]
        public async Task Should_FillEveryColumnFromItsSource_When_Refreshed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var testType = await Rows.ClassificationValueIdAsync(World.Acme.Company, "test_type", "Performance", Cancellation);
            var testLevel = await Rows.ClassificationValueIdAsync(World.Acme.Company, "test_level", "API", Cancellation);

            var fact = await Rows.FactAsync(World.Acme.Company, World.Rich, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(fact.ProjectId, Is.EqualTo(World.Acme.Project), "project_id");
                Assert.That(fact.RunId, Is.EqualTo(World.Run), "run_id");
                Assert.That(fact.PlanId, Is.Null, "plan_id");
                Assert.That(fact.SuiteId, Is.EqualTo(World.Suite), "suite_id");
                Assert.That(fact.SuitePath, Is.EqualTo("s1"), "suite_path");
                Assert.That(fact.ConfigurationId, Is.Not.Null, "configuration_id");
                Assert.That(fact.StatusKind, Is.EqualTo("PASSED"), "status_kind");
                Assert.That(fact.CountsAsPass, Is.True, "counts_as_pass");
                Assert.That(fact.AutomationStatus, Is.EqualTo("AUTOMATED"), "automation_status");
                Assert.That(fact.Source, Is.EqualTo("MANUAL"), "source");
                Assert.That(fact.DurationMs, Is.EqualTo(4200L), "duration_ms");
                Assert.That(fact.ExecutedAt, Is.EqualTo(FactRefreshSeeder.ExecutedAt), "executed_at");
                Assert.That(fact.TestTypeId, Is.EqualTo(testType), "test_type_id");
                Assert.That(fact.TestLevelId, Is.EqualTo(testLevel), "test_level_id");
            });
        }

        [Test]
        public async Task Should_HoldEveryFeature_When_TheCaseCarriesTwo()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var fact = await Rows.FactAsync(World.Acme.Company, World.Rich, Cancellation);

            Assert.That(fact.FeatureIds, Is.EquivalentTo(new[] { World.Billing, World.Search }));
        }

        [Test]
        public async Task Should_HoldAnEmptyFeatureList_When_TheCaseIsUnclassified()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var fact = await Rows.FactAsync(World.Acme.Company, World.Amended, Cancellation);

            Assert.That(fact.FeatureIds, Is.Empty);
        }
    }

    public sealed class FrozenDimensions : FactFixture
    {
        [Test]
        public async Task Should_CorrectTheResultColumns_When_AResultIsAmended()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var before = await Rows.FactAsync(World.Acme.Company, World.Amended, Cancellation);
            await Seed.CaseVerdictAmendedAsync(World.Acme.Company, World.Acme.Project, World.Amended, "Failed", Cancellation);
            await Seed.CaseResultTimedAsync(
                World.Acme.Company, World.Amended, FactRefreshSeeder.ExecutedAt.AddSeconds(3600), 900, Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var fact = await Rows.FactAsync(World.Acme.Company, World.Amended, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before.StatusKind, Is.EqualTo("PASSED"), "status_kind before");
                Assert.That(fact.StatusKind, Is.EqualTo("FAILED"), "status_kind");
                Assert.That(fact.CountsAsPass, Is.False, "counts_as_pass");
                Assert.That(fact.DurationMs, Is.EqualTo(900L), "duration_ms");
                Assert.That(fact.ExecutedAt, Is.EqualTo(FactRefreshSeeder.ExecutedAt.AddSeconds(3600)), "executed_at");
            });
        }

        [Test]
        public async Task Should_KeepTheDimensionsAsOfTheResult_When_TheCaseIsReclassifiedAndMoved()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Seed.CaseDeclassifiedAsync(World.Acme.Company, World.Moved, Cancellation);
            await Seed.CaseClassifiedAsync(World.Acme.Company, World.Moved, World.Later, Cancellation);
            await Seed.CaseAutomationAsync(World.Acme.Company, World.Moved, "AUTOMATED", null, Cancellation);
            await Seed.CaseMovedAsync(World.Acme.Company, World.Moved, World.OtherSuite, Cancellation);

            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var fact = await Rows.FactAsync(World.Acme.Company, World.Moved, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(fact.FeatureIds, Is.EqualTo(new[] { World.Billing }), "feature_ids");
                Assert.That(fact.AutomationStatus, Is.EqualTo("MANUAL"), "automation_status");
                Assert.That(fact.SuiteId, Is.EqualTo(World.Suite), "suite_id");
                Assert.That(fact.SuitePath, Is.EqualTo("s1"), "suite_path");
            });
        }
    }

    public sealed class Isolation : FactFixture
    {
        [Test]
        public async Task Should_ProjectNothingInAnotherCompany_When_OneCompanyIsRefreshed()
        {
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            var before = await Rows.FactCaseIdsAsync(World.Umbra.Company, Cancellation);

            await Refresh.FactsAsync(World.Umbra.Company, Cancellation);
            var after = await Rows.FactCaseIdsAsync(World.Umbra.Company, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.Empty, "after Acme's refresh");
                Assert.That(after, Is.EqualTo(new[] { World.Foreign }), "after Umbra's own");
            });
        }

        [Test]
        public void Should_Refuse_When_NoCompanyIsSet() =>
            Assert.ThrowsAsync<CompanyContextMissingException>(() => Refresh.FactsWithNoCompanyAsync(Cancellation));

        [Test]
        public void Should_Refuse_When_TheScopeIsTheInstance() =>
            Assert.ThrowsAsync<CompanyContextMissingException>(() => Refresh.FactsInTheInstanceScopeAsync(Cancellation));
    }
}
