using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The aggregate execution report's sections about the executions the policy collapses: quarantine, inconsistent results, the
/// manual and automated split and the retries. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/AggregateVariabilityTest.java</c>.
/// </summary>
public static class AggregateVariabilityTests
{
    private const string Default = "{}";
    private const string All = """{"policy":"ALL"}""";
    private const string Latest = """{"policy":"LATEST"}""";
    private const string Worst = """{"policy":"WORST"}""";

    private const string Inconsistencies = "Inconsistent results";
    private const string SplitSection = "Manual and automated";
    private const string RetrySection = "First attempt and retries";
    private const string QuarantinedSection = "Quarantined cases";
    private const string PassRate = "Pass rate (of contributing executions)";
    private const string TrustedPassRate = "Pass rate (excluding quarantined cases)";
    private const string QuarantinedCount = "Quarantined cases in this selection";
    private const string Reason = "Red in every run since the migration";

    [Category("DotnetOnly")]
    public abstract class VariabilityFixture : DotnetOnlyTest
    {
        protected AggregateVariabilityWorld World { get; private set; } = null!;

        protected ReportComputationFlow Reports => new(App, World.Acme, Cancellation);

        [SetUp]
        public async Task SeedTheHistory()
        {
            World = await new AggregateVariabilitySeeder(Seed).SeedAsync(Cancellation);
            await new ReportingRefreshFlow(App).FactsAsync(World.Acme.Company, Cancellation);
        }
    }

    public sealed class Fixture : VariabilityFixture
    {
        [Test]
        public async Task Should_HoldElevenResultsOverSixCases_When_Seeded()
        {
            var all = await Reports.AggregateAsync(All);
            var resolved = await Reports.AggregateAsync(Default);

            Assert.Multiple(() =>
            {
                Assert.That(all.ContributingExecutions(), Is.EqualTo(11), "recorded executions");
                Assert.That(resolved.ContributingExecutions(), Is.EqualTo(6), "cases, under the default policy");
                Assert.That(resolved.RowsByPair(SplitSection), Does.ContainKey("AUTOMATED · INGESTED"));
                Assert.That(resolved.RowsByPair(SplitSection), Does.ContainKey("AUTOMATED · MANUAL"));
                Assert.That(resolved.RowsByPair(SplitSection), Does.ContainKey("MANUAL · MANUAL"));
            });
        }

        [Test]
        public async Task Should_SaySoInEverySection_When_TheSelectionMatchesNothing()
        {
            var model = await Reports.AggregateAsync($$"""{"planIds":["{{Ids.NewId()}}"]}""");

            Assert.Multiple(() =>
            {
                Assert.That(model.TableOf(Inconsistencies), Is.Null, Inconsistencies);
                Assert.That(model.TableOf(SplitSection), Is.Null, SplitSection);
                Assert.That(model.TableOf(RetrySection), Is.Null, RetrySection);
                Assert.That(model.NarrativeOf(Inconsistencies), Is.Not.Empty, Inconsistencies);
                Assert.That(model.NarrativeOf(SplitSection), Is.Not.Empty, SplitSection);
                Assert.That(model.NarrativeOf(RetrySection), Is.Not.Empty, RetrySection);
            });
        }
    }

    public sealed class Quarantine : VariabilityFixture
    {
        [Test]
        public async Task Should_PrintBothRatesAndSaySo_When_NothingIsQuarantined()
        {
            var model = await Reports.AggregateAsync(All);

            Assert.Multiple(() =>
            {
                Assert.That(model.Value(TrustedPassRate), Is.EqualTo(model.Value(PassRate)));
                Assert.That(model.Value(QuarantinedCount), Does.StartWith("0 (0 executions"));
                Assert.That(model.NarrativeOf(QuarantinedSection), Does.Contain("No case in this project is quarantined"));
            });
        }

        [Test]
        public async Task Should_LeaveTheHeadlineAndTheStatusesAlone_When_ACaseIsQuarantined()
        {
            var before = await Reports.AggregateAsync(All);
            await Seed.CaseQuarantinedAsync(
                World.Acme.Company, World.AlwaysFailing, World.Quarantiner, Reason, Cancellation);

            var after = await Reports.AggregateAsync(All);

            Assert.Multiple(() =>
            {
                Assert.That(after.Value(PassRate), Is.EqualTo(before.Value(PassRate)));
                Assert.That(after.ContributingExecutions(), Is.EqualTo(11));
                Assert.That(after.RowsOf("Results"), Is.EqualTo(before.RowsOf("Results")));
            });
        }

        [Test]
        public async Task Should_MoveTheExcludedRate_When_ACaseIsQuarantined()
        {
            var before = await Reports.AggregateAsync(All);
            await Seed.CaseQuarantinedAsync(
                World.Acme.Company, World.AlwaysFailing, World.Quarantiner, Reason, Cancellation);

            var after = await Reports.AggregateAsync(All);

            Assert.Multiple(() =>
            {
                Assert.That(after.Value(TrustedPassRate), Is.Not.EqualTo(before.Value(PassRate)));
                Assert.That(after.Value(QuarantinedCount), Is.EqualTo("1 (2 executions, not counted in the rate above)"));
            });
        }

        [Test]
        public async Task Should_NameTheCaseAndTheReason_When_ACaseIsQuarantined()
        {
            await Seed.CaseQuarantinedAsync(
                World.Acme.Company, World.AlwaysFailing, World.Quarantiner, Reason, Cancellation);

            var model = await Reports.AggregateAsync(All);

            var table = model.TableOf(QuarantinedSection);
            Assert.Multiple(() =>
            {
                Assert.That(table?.Columns, Is.EqualTo(new[] { "Case", "Reason", "Quarantined at" }));
                Assert.That(table?.Rows, Has.Count.EqualTo(1));
                Assert.That(table?.Rows.Select(row => row[0]), Is.EqualTo(new[] { "TC-6 — Case TC-6" }));
                Assert.That(table?.Rows.Select(row => row[1]), Is.EqualTo(new[] { Reason }));
            });
        }

        [Test]
        public async Task Should_CountTheExclusionOverTheResolvedSet_When_ThePolicyCollapsesTheCase()
        {
            await Seed.CaseQuarantinedAsync(
                World.Acme.Company, World.AlwaysFailing, World.Quarantiner, Reason, Cancellation);

            var all = await Reports.AggregateAsync(All);
            var resolved = await Reports.AggregateAsync(Default);

            Assert.Multiple(() =>
            {
                Assert.That(all.Value(QuarantinedCount), Is.EqualTo("1 (2 executions, not counted in the rate above)"));
                Assert.That(resolved.Value(QuarantinedCount), Is.EqualTo("1 (1 execution, not counted in the rate above)"));
            });
        }
    }

    public sealed class Inconsistency : VariabilityFixture
    {
        [Test]
        public async Task Should_ListTheCaseWithBothCounts_When_ItPassedAndFailed()
        {
            var model = await Reports.AggregateAsync(Default);

            var rows = model.RowsByLabel(Inconsistencies);
            Assert.That(rows, Does.ContainKey("TC-1 — Case TC-1"));
            Assert.That(
                rows["TC-1 — Case TC-1"].Skip(1).Take(3), Is.EqualTo(new[] { "2", "1", "1" }), "executions, passed, failed");
        }

        [Test]
        public async Task Should_ListTheSameCasesUnderEveryPolicy_When_ThePolicyCollapsesThem()
        {
            var latest = await Reports.AggregateAsync(Latest);
            var all = await Reports.AggregateAsync(All);
            var worst = await Reports.AggregateAsync(Worst);

            Assert.Multiple(() =>
            {
                Assert.That(latest.RowsByLabel(Inconsistencies), Does.ContainKey("TC-1 — Case TC-1"));
                Assert.That(latest.RowsByLabel(Inconsistencies), Is.EqualTo(all.RowsByLabel(Inconsistencies)), "against ALL");
                Assert.That(all.RowsByLabel(Inconsistencies), Is.EqualTo(worst.RowsByLabel(Inconsistencies)), "against WORST");
            });
        }

        [Test]
        public async Task Should_NotListTheCase_When_ItWasBlockedThenPassed()
        {
            var model = await Reports.AggregateAsync(Default);

            Assert.That(model.RowsByLabel(Inconsistencies).Keys, Does.Not.Contain("TC-4 — Case TC-4"));
        }

        [Test]
        public async Task Should_ListNeitherCase_When_ItsResultsAgree()
        {
            var model = await Reports.AggregateAsync(Default);

            Assert.Multiple(() =>
            {
                Assert.That(model.RowsByLabel(Inconsistencies).Keys, Does.Not.Contain("TC-5 — Case TC-5"), "always passed");
                Assert.That(model.RowsByLabel(Inconsistencies).Keys, Does.Not.Contain("TC-6 — Case TC-6"), "always failed");
            });
        }

        [Test]
        public async Task Should_SayWhereTheDisagreementIs_When_ACaseIsListed()
        {
            var model = await Reports.AggregateAsync(Default);

            var rows = model.RowsByLabel(Inconsistencies);
            Assert.Multiple(() =>
            {
                Assert.That(rows["TC-1 — Case TC-1"][4], Is.EqualTo("Within one configuration and version"));
                Assert.That(rows["TC-2 — Case TC-2"][4], Is.EqualTo("Across configurations"));
                Assert.That(rows["TC-3 — Case TC-3"][4], Is.EqualTo("Across versions"));
            });
        }

        [Test]
        public async Task Should_NameCasesByKeyAndTitle_When_TheyAreListed()
        {
            var model = await Reports.AggregateAsync(Default);

            var labels = model.RowsByLabel(Inconsistencies).Keys;
            Assert.Multiple(() =>
            {
                Assert.That(labels, Is.Not.Empty);
                Assert.That(labels, Has.None.Match("[0-9a-f]{8}-[0-9a-f]{4}-"));
            });
        }

        [Test]
        public async Task Should_SayNoCaseDid_When_NothingWasRetriedInTheRange()
        {
            var model = await Reports.AggregateAsync("""{"to":"2026-05-02T00:00:00Z"}""");

            Assert.Multiple(() =>
            {
                Assert.That(model.TableOf(Inconsistencies), Is.Null);
                Assert.That(
                    model.NarrativeOf(Inconsistencies), Does.Contain("No case in this selection both passed and failed"));
            });
        }
    }

    public sealed class Split : VariabilityFixture
    {
        [Test]
        public async Task Should_CrossTheCaseStatusWithTheResultSource_When_Split()
        {
            var model = await Reports.AggregateAsync(Latest);

            var rows = model.RowsByPair(SplitSection);
            Assert.That(rows, Does.ContainKey("AUTOMATED · MANUAL"));
            Assert.That(rows["AUTOMATED · MANUAL"][2], Is.EqualTo("2"), "executions");
        }

        [Test]
        public async Task Should_ShareEachRowsOwnExecutions_When_GivingAPassRate()
        {
            var model = await Reports.AggregateAsync(Latest);

            var byHand = model.RowsByPair(SplitSection)["AUTOMATED · MANUAL"];
            Assert.Multiple(() =>
            {
                Assert.That(byHand[3], Is.EqualTo("1"), "passed");
                Assert.That(byHand[4], Is.EqualTo("50.0%"), "pass rate");
            });
        }

        [Test]
        public async Task Should_NameTheMismatch_When_TheTwoColumnsDisagree()
        {
            var model = await Reports.AggregateAsync(Default);

            Assert.Multiple(() =>
            {
                Assert.That(model.NarrativeOf(SplitSection), Does.Contain("automation status is the case's"));
                Assert.That(model.NarrativeOf(SplitSection), Does.Contain("not a category"));
            });
        }
    }

    public sealed class Retries : VariabilityFixture
    {
        [Test]
        public async Task Should_CountPerCaseConfigurationAndVersion_When_ResultsWereRetried()
        {
            var model = await Reports.AggregateAsync(Default);

            var outcomes = model.CountsByLabel(RetrySection);
            Assert.Multiple(() =>
            {
                Assert.That(outcomes.Values.Sum(), Is.EqualTo(8), "groups");
                Assert.That(outcomes["Passed on the first attempt"], Is.EqualTo(3));
                Assert.That(outcomes["Passed only after a retry"], Is.EqualTo(2));
                Assert.That(outcomes["Never passed"], Is.EqualTo(3));
            });
        }

        [Test]
        public async Task Should_IgnoreThePolicy_When_CountingRetries()
        {
            var latest = await Reports.AggregateAsync(Latest);
            var all = await Reports.AggregateAsync(All);
            var worst = await Reports.AggregateAsync(Worst);

            Assert.Multiple(() =>
            {
                Assert.That(latest.CountsByLabel(RetrySection), Is.EqualTo(all.CountsByLabel(RetrySection)), "against ALL");
                Assert.That(all.CountsByLabel(RetrySection), Is.EqualTo(worst.CountsByLabel(RetrySection)), "against WORST");
                Assert.That(latest.CountsByLabel(RetrySection)["Passed only after a retry"], Is.EqualTo(2));
            });
        }

        [Test]
        public async Task Should_NameTheUnitInTheColumnHeading_When_TheTableIsDrawn()
        {
            var model = await Reports.AggregateAsync(Default);

            Assert.That(model.TableOf(RetrySection)?.Columns.ElementAtOrDefault(1), Is.EqualTo("Case, configuration and version"));
        }
    }
}
