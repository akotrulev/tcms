using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The aggregate execution report's selection, and what it must not quietly drop: the facets, the half-open date range, the
/// feature section and <c>WORST</c>. Ported from <c>backend/src/test/java/com/tcms/reporting/AggregateSelectionTest.java</c>.
/// </summary>
public static class AggregateSelectionTests
{
    private const string Whole = """{"policy":"ALL"}""";

    [Category("DotnetOnly")]
    public abstract class SelectionFixture : DotnetOnlyTest
    {
        protected AggregateSelectionWorld World { get; private set; } = null!;

        protected ReportComputationFlow Reports => new(App, World.Acme, Cancellation);

        [SetUp]
        public async Task SeedTheSelection()
        {
            World = await new AggregateSelectionSeeder(Seed).SeedAsync(Cancellation);
            await new ReportingRefreshFlow(App).FactsAsync(World.Acme.Company, Cancellation);
        }
    }

    public sealed class Fixture : SelectionFixture
    {
        [Test]
        public async Task Should_HoldEveryRowTheNarrowingsDependOn_When_Seeded()
        {
            var model = await Reports.AggregateAsync(Whole);

            Assert.Multiple(() =>
            {
                Assert.That(model.ContributingExecutions(), Is.EqualTo(8), "recorded executions");
                Assert.That(model.CountsByLabel("Results"), Does.ContainKey("RETEST"));
                Assert.That(model.CountsByLabel("Failures by feature"), Does.ContainKey("(no feature)"));
                Assert.That(model.CountsByLabel("Failures by feature"), Does.ContainKey("Payments"));
                Assert.That(model.CountsByLabel("Failures by feature"), Does.ContainKey("Refunds"));
            });
        }
    }

    public sealed class EmptyFacets : SelectionFixture
    {
        [Test]
        public async Task Should_SelectEverything_When_EveryFacetArrayIsEmpty()
        {
            var unnarrowed = await Reports.AggregateAsync(Whole);

            var empties = await Reports.AggregateAsync(
                """{"policy":"ALL","planIds":[],"featureIds":[],"configurationIds":[],"suitePaths":[]}""");

            Assert.Multiple(() =>
            {
                Assert.That(empties.ContributingExecutions(), Is.EqualTo(unnarrowed.ContributingExecutions()));
                Assert.That(empties.ContributingExecutions(), Is.Positive);
            });
        }

        [Test]
        public async Task Should_SayEveryRecordedExecution_When_NothingIsNarrowed()
        {
            var model = await Reports.AggregateAsync(Whole);

            Assert.That(
                model.Metadata.Select(entry => entry.Value), Does.Contain("Every recorded execution in this project"));
        }
    }

    public sealed class Facets : SelectionFixture
    {
        [Test]
        public async Task Should_ExcludeTheOtherPlanAndTheRunsWithNone_When_PlansAreNamed()
        {
            var planA = await Reports.AggregateAsync($$"""{"policy":"ALL","planIds":["{{World.PlanA}}"]}""");
            var both = await Reports.AggregateAsync(
                $$"""{"policy":"ALL","planIds":["{{World.PlanA}}","{{World.PlanB}}"]}""");
            var whole = await Reports.AggregateAsync(Whole);

            Assert.Multiple(() =>
            {
                Assert.That(planA.ContributingExecutions(), Is.EqualTo(3), "plan A");
                Assert.That(both.ContributingExecutions(), Is.EqualTo(5), "plans A and B");
                Assert.That(both.ContributingExecutions(), Is.LessThan(whole.ContributingExecutions()));
            });
        }

        [Test]
        public async Task Should_UnionTheFeatures_When_TwoAreNamed()
        {
            var payments = await Reports.AggregateAsync($$"""{"policy":"ALL","featureIds":["{{World.Payments}}"]}""");
            var either = await Reports.AggregateAsync(
                $$"""{"policy":"ALL","featureIds":["{{World.Payments}}","{{World.Refunds}}"]}""");
            var whole = await Reports.AggregateAsync(Whole);

            Assert.Multiple(() =>
            {
                Assert.That(payments.ContributingExecutions(), Is.EqualTo(3), "Payments");
                Assert.That(either.ContributingExecutions(), Is.EqualTo(4), "Payments or Refunds");
                Assert.That(whole.ContributingExecutions(), Is.GreaterThan(either.ContributingExecutions()));
            });
        }

        [Test]
        public async Task Should_MatchTheFrozenPath_When_ASuitePathIsNamed()
        {
            var billing = await Reports.AggregateAsync("""{"policy":"ALL","suitePaths":["s1"]}""");
            var whole = await Reports.AggregateAsync(Whole);

            Assert.Multiple(() =>
            {
                Assert.That(billing.ContributingExecutions(), Is.EqualTo(4), "Billing");
                Assert.That(billing.ContributingExecutions(), Is.LessThan(whole.ContributingExecutions()));
            });
        }
    }

    public sealed class Configurations : SelectionFixture
    {
        [Test]
        public async Task Should_KeepOneRowPerConfiguration_When_ThePolicyIsLatestPerConfig()
        {
            var latest = await Reports.AggregateAsync("""{"policy":"LATEST"}""");

            var perConfiguration = await Reports.AggregateAsync("""{"policy":"LATEST_PER_CONFIG"}""");

            Assert.That(perConfiguration.ContributingExecutions(), Is.EqualTo(latest.ContributingExecutions() + 1));
        }

        [Test]
        public async Task Should_ExcludeTheOtherConfiguration_When_OneIsNamed()
        {
            var firefox = await Reports.AggregateAsync($$"""{"policy":"ALL","configurationIds":["{{World.Firefox}}"]}""");
            var whole = await Reports.AggregateAsync(Whole);

            Assert.Multiple(() =>
            {
                Assert.That(firefox.ContributingExecutions(), Is.EqualTo(1), "Firefox");
                Assert.That(firefox.ContributingExecutions(), Is.LessThan(whole.ContributingExecutions()));
            });
        }
    }

    public sealed class Dates : SelectionFixture
    {
        [Test]
        public async Task Should_CountTheBoundaryRowOnce_When_TheRangeIsSplitOnItsInstant()
        {
            var from = await Reports.AggregateAsync("""{"policy":"ALL","from":"2026-03-10T09:00:01Z"}""");
            var to = await Reports.AggregateAsync("""{"policy":"ALL","to":"2026-03-10T09:00:01Z"}""");

            Assert.Multiple(() =>
            {
                Assert.That(from.ContributingExecutions() + to.ContributingExecutions(), Is.EqualTo(7), "both halves");
                Assert.That(to.ContributingExecutions(), Is.Zero, "before the first result");
            });
        }

        [Test]
        public async Task Should_ExcludeTheUndatedRow_When_ARangeIsGiven()
        {
            var unnarrowed = await Reports.AggregateAsync(Whole);

            var sinceForEver = await Reports.AggregateAsync("""{"policy":"ALL","from":"2000-01-01T00:00:00Z"}""");

            Assert.That(sinceForEver.ContributingExecutions(), Is.EqualTo(unnarrowed.ContributingExecutions() - 1));
        }

        [Test]
        public async Task Should_SelectEachMonth_When_TheRangeIsSplitInApril()
        {
            var before = await Reports.AggregateAsync("""{"policy":"ALL","to":"2026-04-01T00:00:00Z"}""");
            var after = await Reports.AggregateAsync("""{"policy":"ALL","from":"2026-04-01T00:00:00Z"}""");

            Assert.Multiple(() =>
            {
                Assert.That(before.ContributingExecutions(), Is.EqualTo(4), "March");
                Assert.That(after.ContributingExecutions(), Is.EqualTo(3), "June");
            });
        }

        [Test]
        public void Should_Refuse_When_ADateIsMalformed()
        {
            var refusal = Assert.CatchAsync<ArgumentException>(() => Reports.AggregateAsync("""{"from":"yesterday"}"""));

            Assert.That(refusal?.Message, Does.Contain("from"));
        }

        [Test]
        public void Should_Refuse_When_TheRangeRunsBackwards()
        {
            var refusal = Assert.CatchAsync<ArgumentException>(
                () => Reports.AggregateAsync("""{"from":"2026-06-01T00:00:00Z","to":"2026-03-01T00:00:00Z"}"""));

            Assert.That(refusal?.Message, Does.Contain("covers nothing"));
        }

        [Test]
        public void Should_RefuseNamingThePolicies_When_ThePolicyIsUnknown()
        {
            var refusal = Assert.CatchAsync<ArgumentException>(() => Reports.AggregateAsync("""{"policy":"NEWEST"}"""));

            Assert.That(refusal?.Message, Does.Contain("LATEST"));
        }
    }

    public sealed class Features : SelectionFixture
    {
        [Test]
        public async Task Should_CountAnUnclassifiedCaseInARowOfItsOwn_When_ItCarriesNoFeature()
        {
            var model = await Reports.AggregateAsync(Whole);

            Assert.That(model.CountsByLabel("Failures by feature")["(no feature)"], Is.EqualTo(4));
        }

        [Test]
        public async Task Should_CountACaseUnderBothFeatures_When_ItCarriesTwo()
        {
            var model = await Reports.AggregateAsync(Whole);

            var rows = model.CountsByLabel("Failures by feature");
            Assert.Multiple(() =>
            {
                Assert.That(rows["Payments"], Is.EqualTo(3), "Payments");
                Assert.That(rows["Refunds"], Is.EqualTo(2), "Refunds");
                Assert.That(rows.Values.Sum(), Is.GreaterThan(model.ContributingExecutions()), "the table's total");
                Assert.That(model.NarrativeOf("Failures by feature"), Does.Contain("add up to more than the headline"));
            });
        }

        [Test]
        public async Task Should_StillNameTheFeature_When_ItsValueIsRetired()
        {
            await Seed.ClassificationValueRetiredAsync(World.Acme.Company, World.Payments, Cancellation);

            var model = await Reports.AggregateAsync(Whole);

            Assert.That(model.CountsByLabel("Failures by feature"), Does.ContainKey("Payments"));
        }
    }

    public sealed class Verdicts : SelectionFixture
    {
        [Test]
        public async Task Should_ReadAsPassed_When_ARetestedCaseLaterPassedUnderWorst()
        {
            var model = await Reports.AggregateAsync("""{"policy":"WORST","suitePaths":["s2"]}""");

            var results = model.CountsByLabel("Results");
            Assert.Multiple(() =>
            {
                Assert.That(results.GetValueOrDefault("PASSED"), Is.EqualTo(2), "PASSED");
                Assert.That(results.GetValueOrDefault("RETEST"), Is.Zero, "RETEST");
            });
        }
    }
}
