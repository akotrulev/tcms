using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

public static partial class PlanStatisticsEndpointTests
{
    /// <summary>Every row against the same denominator, and the lists a release meeting reads.</summary>
    public sealed class Breakdowns : StagedStatisticsFixture
    {
        [Test]
        public async Task Should_CoverEverySuiteHoldingAnInScopeCase_When_BrokenDownBySuite()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.BySuite.Select(row => row.SuiteName), Is.EquivalentTo(new[] { "Refunds", "Spare" }));
            var refunds = statistics.BySuite.Single(row => row.SuiteName == "Refunds");
            var spare = statistics.BySuite.Single(row => row.SuiteName == "Spare");
            Assert.Multiple(() =>
            {
                Assert.That(refunds.Counts.Total, Is.EqualTo(3), "Refunds total");
                Assert.That(refunds.Counts.NotRun, Is.EqualTo(2), "Refunds notRun");
                Assert.That(spare.Counts.Passed, Is.EqualTo(1), "Spare passed");
                Assert.That(spare.Counts.Total, Is.EqualTo(1), "Spare total");
            });
        }

        [TestCase("LATEST")]
        [TestCase("WORST")]
        [TestCase("LATEST_PER_CONFIG")]
        [TestCase("ALL")]
        public async Task Should_HaveARowForBothConfigurations_When_AnyPolicyIsAsked(string policy)
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, policy, HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.ByConfiguration.Select(row => row.Configuration), Is.EqualTo(new[] { "Default", "Safari" }));
        }

        [Test]
        public async Task Should_DenominateEveryConfigurationOverTheWholeScope_When_BrokenDownByConfiguration()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.ByConfiguration.Select(row => row.Counts.Total), Is.EqualTo(new[] { 4, 4 }));
        }

        [Test]
        public async Task Should_SeparateTheEnvironments_When_TheyDisagreeAboutACase()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            var byDefault = statistics.ByConfiguration.Single(row => row.Configuration == "Default");
            var safari = statistics.ByConfiguration.Single(row => row.Configuration == "Safari");
            Assert.Multiple(() =>
            {
                Assert.That(byDefault.Counts.Passed, Is.EqualTo(2), "Default passed");
                Assert.That(byDefault.Counts.Blocked, Is.Zero, "Default blocked");
                Assert.That(safari.Counts.Blocked, Is.EqualTo(1), "Safari blocked");
            });
        }

        [Test]
        public async Task Should_NameTheBlockingCaseAndItsVersion_When_ItsLatestResultIsBlocked()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.Blockers, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(statistics.Blockers[0].CaseId, Is.EqualTo(Sheet.CaseA), "caseId");
                Assert.That(statistics.Blockers[0].CaseVersionNo, Is.EqualTo(1), "caseVersionNo");
                Assert.That(statistics.Blockers[0].Defects, Is.Empty, "defects");
            });
        }

        [TestCase("LATEST")]
        [TestCase("WORST")]
        [TestCase("LATEST_PER_CONFIG")]
        [TestCase("ALL")]
        public async Task Should_KeepTheCaseOnTheBlockerList_When_ItFailedAndLaterPassed(string policy)
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, policy, HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.Blockers.Select(blocker => blocker.CaseId), Does.Contain(Sheet.CaseA));
        }

        [Test]
        public async Task Should_PlotOnePointPerRunWithResultsOldestFirst_When_TheTrendIsRead()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(statistics.Trend.Select(point => point.PassRate), Is.EqualTo(new[] { 50.0, 100.0, 50.0 }), "pass rates");
                Assert.That(statistics.Trend.Select(point => point.ExecutedAt), Is.Ordered, "oldest first");
            });
        }

        [Test]
        public async Task Should_PlotTheSameTrend_When_ThePolicyChanges()
        {
            var all = await Api.Plans(Lead).StatisticsAsync(People.Banking, Sheet.Plan, "ALL", HttpStatusCode.OK, Cancellation);
            var worst = await Api.Plans(Lead).StatisticsAsync(People.Banking, Sheet.Plan, "WORST", HttpStatusCode.OK, Cancellation);

            Assert.That(all.Trend, Is.EqualTo(worst.Trend));
        }
    }

    /// <summary>Exit criteria: evaluated where the numbers allow, null where they do not.</summary>
    public sealed class ExitCriteria : StagedStatisticsFixture
    {
        [SetUp]
        public async Task WriteTheCriteria()
        {
            await Seed.PlanExitCriteriaAsync(
                People.Acme,
                Sheet.Plan,
                """
                [{"metric":"pass_rate","op":">=","value":95,"label":"Pass rate at least 95%"},
                 {"metric":"coverage","op":">=","value":100,"label":"Every case executed"},
                 {"metric":"open_critical","op":"=","value":0,"label":"No open Critical defects"}]
                """,
                Cancellation);
        }

        [Test]
        public async Task Should_EvaluatePassRateAndCoverageOverTheScope_When_StatisticsAreRead()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            var passRate = statistics.ExitCriteria.Single(criterion => criterion.Metric == "pass_rate");
            var coverage = statistics.ExitCriteria.Single(criterion => criterion.Metric == "coverage");
            Assert.Multiple(() =>
            {
                Assert.That(passRate.Actual, Is.EqualTo(25.0), "one passed of four in scope, not of two executed");
                Assert.That(passRate.Met, Is.False, "pass_rate met");
                Assert.That(coverage.Actual, Is.EqualTo(50.0), "coverage actual");
                Assert.That(coverage.Met, Is.False, "coverage met");
            });
        }

        [Test]
        public async Task Should_LeaveMetNull_When_TheMetricCannotBeEvaluated()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            var openCritical = statistics.ExitCriteria.Single(criterion => criterion.Metric == "open_critical");
            Assert.Multiple(() =>
            {
                Assert.That(openCritical.Met, Is.Null, "met: false would say the gate was checked and failed");
                Assert.That(openCritical.Actual, Is.Null, "actual");
            });
        }

        [Test]
        public async Task Should_EvaluateTheCriteriaFromTheDisplayedCounts_When_ThePolicyChanges()
        {
            var latest = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            var all = await Api.Plans(Lead).StatisticsAsync(People.Banking, Sheet.Plan, "ALL", HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(all.Counts.Passed, Is.EqualTo(3), "ALL passed");
                Assert.That(all.Counts.Total, Is.EqualTo(13), "ALL total");
                Assert.That(
                    all.ExitCriteria.Single(criterion => criterion.Metric == "pass_rate").Actual,
                    Is.EqualTo(23.1).Within(0.05),
                    "three of thirteen, rounded to one decimal");
                Assert.That(
                    latest.ExitCriteria.Single(criterion => criterion.Metric == "pass_rate").Actual,
                    Is.EqualTo(25.0),
                    "LATEST pass_rate");
            });
        }

        [Test]
        public async Task Should_NotEvaluate_When_TheOperatorIsUnknown()
        {
            await Seed.PlanExitCriteriaAsync(
                People.Acme, Sheet.Plan, """[{"metric":"pass_rate","op":"=>","value":95,"label":"Typo"}]""", Cancellation);

            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            Assert.That(
                statistics.ExitCriteria.Single(criterion => criterion.Metric == "pass_rate").Met,
                Is.Null,
                "a typo in a text field is not a release blocker");
        }

        [Test]
        public async Task Should_ServeTheCriteriaUnevaluated_When_ThePlanDetailIsRead()
        {
            var detail = await Api.Plans(Lead).GetAsync(People.Banking, Sheet.Plan, Cancellation);

            Assert.That(detail.ExitCriteria.Select(criterion => criterion.Met), Is.EqualTo(new bool?[] { null, null, null }));
        }
    }

    /// <summary>The most dangerous screen in the product: an old figure presented as current.</summary>
    public sealed class Freshness : StagedStatisticsFixture
    {
        [Test]
        public async Task Should_NotBeStaleAndSayWhen_When_ThePlanWasExecutedYesterday()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(statistics.Stale, Is.False, "stale");
                Assert.That(statistics.LatestExecutionAt, Is.Not.Null, "latestExecutionAt");
            });
        }

        [Test]
        public async Task Should_BeStale_When_NothingWasExecutedForFortyDays()
        {
            await Seed.ExecutionsExecutedAtAsync(People.Acme, TargetNow.AddDays(-40), Cancellation);

            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.Stale, Is.True);
        }
    }

    /// <summary>Visibility, the project predicate and the other client.</summary>
    public sealed class Gates : StagedStatisticsFixture
    {
        [Test]
        public async Task Should_Answer200_When_AReaderReads()
        {
            var response = await Api.Plans(Reader).StatisticsRawAsync(People.Banking, Sheet.Plan, null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheTargetIsUnreachable()
        {
            var noGrant = await Api.Plans(NoGrant).StatisticsRawAsync(People.Banking, Sheet.Plan, null, Cancellation);
            var outsider = await Api.Plans(Outsider).StatisticsRawAsync(People.Banking, Sheet.Plan, null, Cancellation);
            var absent = await Api.Plans(Lead).StatisticsRawAsync(People.Banking, Ids.NewId(), null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(noGrant.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "no grant: " + noGrant.Content);
                Assert.That(outsider.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the other client: " + outsider.Content);
                Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "an absent plan: " + absent.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_ThePlanBelongsToASiblingProject()
        {
            var throughBanking = await Api.Plans(Lead).StatisticsRawAsync(People.Banking, Sheet.MobilePlan, null, Cancellation);
            var throughMobile = await Api.Plans(Lead).StatisticsRawAsync(People.Mobile, Sheet.MobilePlan, null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(throughBanking.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "through Banking: " + throughBanking.Content);
                Assert.That(throughMobile.StatusCode, Is.EqualTo(HttpStatusCode.OK), "through its own project: " + throughMobile.Content);
            });
        }
    }

    /// <summary>No plan is arranged, so the answer is the authentication gate's alone.</summary>
    public sealed class Anonymous : PlanStatisticsFixture
    {
        [Test]
        public async Task Should_Answer401_When_StatisticsAreReadWithoutAToken()
        {
            var response = await Api.Plans(string.Empty).StatisticsRawAsync(People.Banking, Ids.NewId(), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
        }
    }
}
