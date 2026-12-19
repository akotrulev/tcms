using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The run summary over the fact log: what its figures are of, the quarantine exclusion, the testers, the frozen suite path and
/// the ways of having nothing to report. Ported from <c>backend/src/test/java/com/tcms/reporting/RunSummaryReportTest.java</c>.
/// </summary>
public static class RunSummaryReportTests
{
    private const string ResultsSection = "Results";
    private const string ByTester = "Progress by tester";
    private const string BySuite = "Results by suite";
    private const string QuarantinedSection = "Quarantined cases";
    private const string PassRate = "Pass rate (of recorded)";
    private const string TrustedPassRate = "Pass rate (excluding quarantined cases)";
    private const string QuarantinedCount = "Quarantined cases in this run";
    private const string Recorded = "Recorded executions";
    private const string Flaky = "Fails on Firefox roughly one run in four";

    [Category("DotnetOnly")]
    public abstract class SummaryFixture : DotnetOnlyTest
    {
        protected RunSummaryWorld World { get; private set; } = null!;

        protected ReportComputationFlow Reports => new(App, World.Acme, Cancellation);

        protected ReportComputationFlow UmbraReports => new(App, World.Umbra, Cancellation);

        protected ReportingRefreshFlow Refresh => new(App);

        protected string RunParameters => $$"""{"runId":"{{World.Run}}"}""";

        [SetUp]
        public async Task SeedTheRuns()
        {
            World = await new RunSummarySeeder(Seed).SeedAsync(Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);
            await Refresh.FactsAsync(World.Umbra.Company, Cancellation);
        }
    }

    public sealed class Meaning : SummaryFixture
    {
        [Test]
        public async Task Should_CountOnlyRecordedExecutionsAndSaySo_When_ACaseHasNoResult()
        {
            var model = await Reports.RunSummaryAsync(RunParameters);

            Assert.Multiple(() =>
            {
                Assert.That(model.Value(Recorded), Is.EqualTo("4"));
                Assert.That(model.Value("Distinct cases"), Is.EqualTo("4"));
                Assert.That(model.Value("Passed"), Is.EqualTo("2"));
                Assert.That(model.Value(PassRate), Is.EqualTo("50.0%"));
                Assert.That(model.NarrativeOf(ResultsSection), Does.Contain("do not appear here at all"));
            });
        }

        [Test]
        public async Task Should_OrderStatusesByKind_When_Tabulating()
        {
            var model = await Reports.RunSummaryAsync(RunParameters);

            string[][] expected = [["PASSED", "2", "50.0%"], ["FAILED", "1", "25.0%"], ["BLOCKED", "1", "25.0%"]];
            Assert.That(model.RowsOf(ResultsSection), Is.EqualTo(expected));
        }

        [Test]
        public async Task Should_SumOnlyTimedExecutions_When_TotallingDuration()
        {
            var model = await Reports.RunSummaryAsync(RunParameters);

            Assert.That(model.Value("Total recorded duration"), Is.EqualTo("3s"));
        }

        [Test]
        public async Task Should_SayThePolicyDoesNotApply_When_SummarisingOneRun()
        {
            var model = await Reports.RunSummaryAsync(RunParameters);

            Assert.That(model.Value("Aggregation policy"), Does.Contain("Not applicable"));
        }
    }

    public sealed class Quarantine : SummaryFixture
    {
        [Test]
        public async Task Should_PrintBothRatesAndSaySo_When_NothingIsQuarantined()
        {
            var model = await Reports.RunSummaryAsync(RunParameters);

            Assert.Multiple(() =>
            {
                Assert.That(model.Value(PassRate), Is.EqualTo("50.0%"));
                Assert.That(model.Value(TrustedPassRate), Is.EqualTo("50.0%"));
                Assert.That(model.Value(QuarantinedCount), Does.StartWith("0 (0 executions"));
                Assert.That(model.NarrativeOf(QuarantinedSection), Does.Contain("No case in this project is quarantined"));
                Assert.That(model.TableOf(QuarantinedSection), Is.Null);
            });
        }

        [Test]
        public async Task Should_MoveOnlyTheSecondRate_When_TheFailureIsQuarantined()
        {
            await Seed.CaseQuarantinedAsync(World.Acme.Company, World.Failed, World.Alice, Flaky, Cancellation);

            var model = await Reports.RunSummaryAsync(RunParameters);

            Assert.Multiple(() =>
            {
                Assert.That(model.Value(PassRate), Is.EqualTo("50.0%"));
                Assert.That(model.Value(TrustedPassRate), Is.EqualTo("66.7%"));
                Assert.That(model.Value(Recorded), Is.EqualTo("4"));
                Assert.That(model.Value(QuarantinedCount), Is.EqualTo("1 (1 execution, not counted in the rate above)"));
            });
        }

        [Test]
        public async Task Should_StillCountTheCaseInEverySection_When_ItIsQuarantined()
        {
            await Seed.CaseQuarantinedAsync(World.Acme.Company, World.Failed, World.Alice, Flaky, Cancellation);

            var model = await Reports.RunSummaryAsync(RunParameters);

            string[][] statuses = [["PASSED", "2", "50.0%"], ["FAILED", "1", "25.0%"], ["BLOCKED", "1", "25.0%"]];
            Assert.Multiple(() =>
            {
                Assert.That(model.RowsOf(ResultsSection), Is.EqualTo(statuses));
                Assert.That(model.RowsOf(ByTester), Has.Some.EqualTo(new[] { "Bob Tester", "1", "0", "0.0%" }));
            });
        }

        [Test]
        public async Task Should_NameTheCaseAndTheReason_When_ACaseIsQuarantined()
        {
            await Seed.CaseQuarantinedAsync(World.Acme.Company, World.Failed, World.Alice, Flaky, Cancellation);

            var model = await Reports.RunSummaryAsync(RunParameters);

            var table = model.TableOf(QuarantinedSection);
            Assert.Multiple(() =>
            {
                Assert.That(table?.Columns, Is.EqualTo(new[] { "Case", "Reason", "Quarantined at" }));
                Assert.That(table?.Rows, Has.Count.EqualTo(1));
                Assert.That(table?.Rows.Select(row => row[0]), Is.EqualTo(new[] { "TC-3 — Case TC-3" }));
                Assert.That(table?.Rows.Select(row => row[1]), Is.EqualTo(new[] { Flaky }));
            });
        }

        [Test]
        public async Task Should_ListItAndCountNothing_When_TheQuarantinedCaseHasNoResult()
        {
            await Seed.CaseQuarantinedAsync(
                World.Acme.Company, World.Unrecorded, World.Alice, "Quarantined before anybody ran it", Cancellation);

            var model = await Reports.RunSummaryAsync(RunParameters);

            Assert.Multiple(() =>
            {
                Assert.That(model.Value(QuarantinedCount), Is.EqualTo("0 (0 executions, not counted in the rate above)"));
                Assert.That(model.Value(TrustedPassRate), Is.EqualTo("50.0%"));
                Assert.That(model.RowsOf(QuarantinedSection), Has.Count.EqualTo(1));
                Assert.That(model.NarrativeOf(QuarantinedSection), Does.Contain("all 1 of them"));
                Assert.That(model.NarrativeOf(QuarantinedSection), Does.Contain("0 of those contributed"));
            });
        }

        [Test]
        public async Task Should_GiveADash_When_EveryRecordedCaseIsQuarantined()
        {
            await Seed.CaseQuarantinedAsync(World.Acme.Company, World.PassedOne, World.Alice, "one", Cancellation);
            await Seed.CaseQuarantinedAsync(World.Acme.Company, World.PassedTwo, World.Alice, "two", Cancellation);
            await Seed.CaseQuarantinedAsync(World.Acme.Company, World.Failed, World.Alice, "three", Cancellation);
            await Seed.CaseQuarantinedAsync(World.Acme.Company, World.Blocked, World.Alice, "four", Cancellation);

            var model = await Reports.RunSummaryAsync(RunParameters);

            Assert.That(model.Value(TrustedPassRate), Is.EqualTo("—"));
        }

        [Test]
        public async Task Should_NotDiscountAnotherProjectsResults_When_ACaseIsQuarantined()
        {
            await Seed.CaseQuarantinedAsync(World.Acme.Company, World.Failed, World.Alice, Flaky, Cancellation);

            var model = await UmbraReports.RunSummaryAsync($$"""{"runId":"{{World.UmbraRun}}"}""");

            Assert.Multiple(() =>
            {
                Assert.That(model.Value(QuarantinedCount), Does.StartWith("0 (0 executions"));
                Assert.That(model.Value(TrustedPassRate), Is.EqualTo("100.0%"));
            });
        }
    }

    public sealed class Testers : SummaryFixture
    {
        [Test]
        public async Task Should_NameTestersByMembership_When_Tabulating()
        {
            var model = await Reports.RunSummaryAsync(RunParameters);

            string[][] expected =
            [
                ["Alice Tester", "2", "2", "100.0%"],
                ["Bob Tester", "1", "0", "0.0%"],
                ["Unattributed", "1", "0", "0.0%"],
            ];
            Assert.That(model.RowsOf(ByTester), Is.EqualTo(expected));
        }

        [Test]
        public async Task Should_ReadAsAFormerMember_When_TheExecutorResolvesToNobody()
        {
            await Seed.FactExecutorReplacedAsync(World.Acme.Company, World.Failed, Ids.NewId(), Cancellation);

            var model = await Reports.RunSummaryAsync(RunParameters);

            Assert.That(model.RowsOf(ByTester).Select(row => row[0]), Has.Some.EqualTo("Former member"));
        }
    }

    public sealed class Suites : SummaryFixture
    {
        [Test]
        public async Task Should_GroupByTheFactsSuitePath_When_Tabulating()
        {
            var model = await Reports.RunSummaryAsync(RunParameters);

            string[][] expected = [["s1", "2", "2", "0"], ["s2", "2", "0", "1"]];
            Assert.That(model.RowsOf(BySuite), Is.EqualTo(expected));
        }

        [Test]
        public async Task Should_StayUnderTheOldPath_When_TheCaseMovedAfterItsResult()
        {
            await Seed.CaseMovedAsync(World.Acme.Company, World.PassedOne, World.Checkout, Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var model = await Reports.RunSummaryAsync(RunParameters);

            string[][] expected = [["s1", "2", "2", "0"], ["s2", "2", "0", "1"]];
            Assert.That(model.RowsOf(BySuite), Is.EqualTo(expected));
        }

        [Test]
        public async Task Should_GiveItARowOfItsOwn_When_ACaseIsFiledNowhere()
        {
            await new RunSummarySeeder(Seed).AddUnfiledFailureAsync(World, Cancellation);
            await Refresh.FactsAsync(World.Acme.Company, Cancellation);

            var model = await Reports.RunSummaryAsync(RunParameters);

            string[][] expected = [["s1", "2", "2", "0"], ["s2", "2", "0", "1"], ["(not filed)", "1", "0", "1"]];
            Assert.That(model.RowsOf(BySuite), Is.EqualTo(expected));
        }
    }

    public sealed class Absences : SummaryFixture
    {
        [Test]
        public async Task Should_SayNothingWasRecorded_When_TheRunWasNeverExecuted()
        {
            var model = await Reports.RunSummaryAsync($$"""{"runId":"{{World.EmptyRun}}"}""");

            Assert.Multiple(() =>
            {
                Assert.That(model.Value(Recorded), Is.EqualTo("0"));
                Assert.That(model.Value(PassRate), Is.EqualTo("—"));
                Assert.That(model.NarrativeOf(ResultsSection), Does.Contain("Nothing has been recorded"));
                Assert.That(model.TableOf(ResultsSection), Is.Null);
            });
        }

        [Test]
        public void Should_Refuse_When_TheRunIsUnknown()
        {
            var refusal = Assert.CatchAsync<ArgumentException>(
                () => Reports.RunSummaryAsync($$"""{"runId":"{{Ids.NewId()}}"}"""));

            Assert.That(refusal?.Message, Does.Contain("no run"));
        }

        [Test]
        public async Task Should_RefuseTheSiblingCompanysRun_When_AskedFromAnotherCompany()
        {
            var parameters = $$"""{"runId":"{{World.UmbraRun}}"}""";

            Assert.CatchAsync<ArgumentException>(() => Reports.RunSummaryAsync(parameters));
            var own = await UmbraReports.RunSummaryAsync(parameters);

            Assert.That(own.Value(Recorded), Is.EqualTo("1"), "its own company's run");
        }

        [Test]
        public void Should_Refuse_When_NoRunIsNamed()
        {
            var refusal = Assert.CatchAsync<ArgumentException>(() => Reports.RunSummaryWithNoParametersAsync());

            Assert.That(refusal?.Message, Does.Contain("runId"));
        }
    }
}
