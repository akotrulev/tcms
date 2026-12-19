using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The aggregate execution report's version divergence section: which cases ran at more than one version, and which of
/// those versions reached the totals. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/AggregateVersionDivergenceTest.java</c>.
/// </summary>
public static class AggregateVersionDivergenceTests
{
    private const string Default = "{}";
    private const string All = """{"policy":"ALL"}""";
    private const string Latest = """{"policy":"LATEST"}""";
    private const string LatestPerConfig = """{"policy":"LATEST_PER_CONFIG"}""";
    private const string Worst = """{"policy":"WORST"}""";
    private const string BeforeAnyRewrite = """{"to":"2026-05-02T00:00:00Z"}""";

    private const string DivergenceSection = "Version divergence";
    private const string Flag = "Cases executed at more than one version";

    [Category("DotnetOnly")]
    public abstract class DivergenceFixture : DotnetOnlyTest
    {
        protected ReportingProject Acme { get; private set; } = null!;

        protected ReportComputationFlow Reports => new(App, Acme, Cancellation);

        [SetUp]
        public async Task SeedTheHistory()
        {
            Acme = await new AggregateVersionDivergenceSeeder(Seed).SeedAsync(Cancellation);
            await new ReportingRefreshFlow(App).FactsAsync(Acme.Company, Cancellation);
        }
    }

    public sealed class Fixture : DivergenceFixture
    {
        [Test]
        public async Task Should_HoldElevenResultsOverFiveCases_When_Seeded()
        {
            var all = await Reports.AggregateAsync(All);
            var resolved = await Reports.AggregateAsync(Default);

            Assert.Multiple(() =>
            {
                Assert.That(all.ContributingExecutions(), Is.EqualTo(11), "recorded executions");
                Assert.That(resolved.ContributingExecutions(), Is.EqualTo(5), "cases, under the default policy");
            });
        }

        [Test]
        public async Task Should_SayNothingContributes_When_TheSelectionMatchesNothing()
        {
            var model = await Reports.AggregateAsync($$"""{"planIds":["{{Ids.NewId()}}"]}""");

            Assert.Multiple(() =>
            {
                Assert.That(model.TableOf(DivergenceSection), Is.Null);
                Assert.That(model.NarrativeOf(DivergenceSection), Does.Contain("No results contribute to this selection"));
            });
        }
    }

    public sealed class Divergence : DivergenceFixture
    {
        [Test]
        public async Task Should_ListTheSameVersionsUnderEveryPolicy_When_ThePolicyLeavesOnePerCase()
        {
            var latest = await Reports.AggregateAsync(Latest);
            var all = await Reports.AggregateAsync(All);
            var worst = await Reports.AggregateAsync(Worst);

            var counts = latest.DivergenceCounts();
            Assert.Multiple(() =>
            {
                Assert.That(counts, Does.ContainKey("TC-1 — Case TC-1 · v1"));
                Assert.That(counts, Does.ContainKey("TC-1 — Case TC-1 · v2"));
                Assert.That(counts.GetValueOrDefault("TC-1 — Case TC-1 · v1"), Is.EqualTo(new[] { "1", "0", "1" }));
                Assert.That(counts, Is.EqualTo(all.DivergenceCounts()), "against ALL");
                Assert.That(all.DivergenceCounts(), Is.EqualTo(worst.DivergenceCounts()), "against WORST");
            });
        }

        [Test]
        public async Task Should_ListTheCaseWithNoCallout_When_ItFailedAtBothVersions()
        {
            var model = await Reports.AggregateAsync(Default);

            Assert.Multiple(() =>
            {
                Assert.That(model.DivergentVersions(), Does.Contain("TC-2 — Case TC-2 · v1"));
                Assert.That(model.DivergentVersions(), Does.Contain("TC-2 — Case TC-2 · v2"));
                Assert.That(model.RowsByLabel("Inconsistent results").Keys, Does.Not.Contain("TC-2 — Case TC-2"));
                Assert.That(model.RowsByLabel("Inconsistent results").Keys, Does.Contain("TC-1 — Case TC-1"));
            });
        }

        [Test]
        public async Task Should_NotListTheCase_When_ItRanTwiceAtOneVersion()
        {
            var model = await Reports.AggregateAsync(Default);

            Assert.Multiple(() =>
            {
                Assert.That(model.DivergentVersions(), Is.Not.Empty);
                Assert.That(model.DivergentVersions(), Has.None.StartsWith("TC-4"));
            });
        }

        [Test]
        public async Task Should_PutTheMostDividedCaseFirst_When_Ordering()
        {
            var model = await Reports.AggregateAsync(Default);

            Assert.That(
                model.DivergentVersions().Take(3),
                Is.EqualTo(new[] { "TC-3 — Case TC-3 · v1", "TC-3 — Case TC-3 · v2", "TC-3 — Case TC-3 · v3" }));
        }

        [Test]
        public async Task Should_NameCaseAndVersionWithoutIds_When_TheyAreListed()
        {
            var model = await Reports.AggregateAsync(Default);

            Assert.Multiple(() =>
            {
                Assert.That(model.DivergentVersions(), Is.Not.Empty);
                Assert.That(model.DivergentVersions(), Has.None.Match("[0-9a-f]{8}-[0-9a-f]{4}-"));
            });
        }

        [Test]
        public async Task Should_SayEveryCaseRanAtOneVersion_When_NothingWasRewrittenInTheRange()
        {
            var model = await Reports.AggregateAsync(BeforeAnyRewrite);

            Assert.Multiple(() =>
            {
                Assert.That(model.TableOf(DivergenceSection), Is.Null);
                Assert.That(
                    model.NarrativeOf(DivergenceSection), Does.Contain("Every case in this selection was executed at one version"));
            });
        }

        [Test]
        public async Task Should_PrintTheFlaggedCount_When_ItIsZeroAsWell()
        {
            var whole = await Reports.AggregateAsync(Default);
            var narrowed = await Reports.AggregateAsync(BeforeAnyRewrite);

            Assert.Multiple(() =>
            {
                Assert.That(whole.Value(Flag), Is.EqualTo("4"), "the whole history");
                Assert.That(narrowed.Value(Flag), Is.EqualTo("0"), "before any rewrite");
            });
        }
    }

    public sealed class Counted : DivergenceFixture
    {
        [Test]
        public async Task Should_CountOneVersionPerCase_When_ThePolicyIsLatest()
        {
            var model = await Reports.AggregateAsync(Latest);

            var counted = model.CountedVersions();
            Assert.Multiple(() =>
            {
                Assert.That(counted, Has.Count.EqualTo(4));
                Assert.That(counted.Values, Is.All.Length.EqualTo(1));
                Assert.That(counted.GetValueOrDefault("TC-1 — Case TC-1"), Is.EqualTo(new[] { "v2" }));
                Assert.That(model.NarrativeOf(DivergenceSection), Does.Contain("one version of each case reaches the totals"));
            });
        }

        [Test]
        public async Task Should_CountEveryVersion_When_ThePolicyIsAll()
        {
            var model = await Reports.AggregateAsync(All);

            Assert.Multiple(() =>
            {
                Assert.That(
                    model.CountedVersions().GetValueOrDefault("TC-3 — Case TC-3"), Is.EqualTo(new[] { "v1", "v2", "v3" }));
                Assert.That(model.NarrativeOf(DivergenceSection), Does.Contain("those totals average results across versions"));
            });
        }

        [Test]
        public async Task Should_BlendVersions_When_TwoConfigurationsPinnedDifferentOnes()
        {
            var perConfiguration = await Reports.AggregateAsync(LatestPerConfig);
            var latest = await Reports.AggregateAsync(Latest);

            Assert.Multiple(() =>
            {
                Assert.That(
                    perConfiguration.CountedVersions().GetValueOrDefault("TC-5 — Case TC-5"),
                    Is.EqualTo(new[] { "v1", "v2" }));
                Assert.That(latest.CountedVersions().GetValueOrDefault("TC-5 — Case TC-5"), Is.EqualTo(new[] { "v2" }));
                Assert.That(
                    perConfiguration.NarrativeOf(DivergenceSection), Does.Contain("those totals average results across versions"));
            });
        }

        [Test]
        public async Task Should_CountTheOlderVersion_When_WorstPrefersItsFailure()
        {
            var worst = await Reports.AggregateAsync(Worst);
            var latest = await Reports.AggregateAsync(Latest);

            Assert.Multiple(() =>
            {
                Assert.That(worst.CountedVersions().GetValueOrDefault("TC-1 — Case TC-1"), Is.EqualTo(new[] { "v1" }));
                Assert.That(latest.CountedVersions().GetValueOrDefault("TC-1 — Case TC-1"), Is.EqualTo(new[] { "v2" }));
            });
        }
    }
}
