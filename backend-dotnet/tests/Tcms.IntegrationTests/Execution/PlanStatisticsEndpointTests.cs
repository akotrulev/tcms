using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>GET /projects/{projectId}/plans/{planId}/statistics</c> — where a plan stands, under each aggregation policy. Ported from
/// <c>backend/src/test/java/com/tcms/execution/PlanStatisticsEndpointTest.java</c>, one nested fixture per Java nested class,
/// under the Java name.
/// </summary>
/// <remarks>
/// <para>What the Java class caught: the plan's <c>caseCount</c> and <c>counts.total</c> disagreeing; a case in an unfinished run
/// counted twice; the aggregation parameter ignored; coverage moving with the policy; an unevaluated criterion rendered as a failed
/// gate; and a case added after the last run deflating the pass rate instead of landing in coverage.</para>
/// <para>Differs from the Java class: each test seeds two fresh companies; the list row and the detail are each asserted against the
/// same literals where the Java computed one from the other; the loops over the policies are test cases. Added: an anonymous
/// <c>401</c>.</para>
/// </remarks>
public static partial class PlanStatisticsEndpointTests
{
    /// <summary>One expansion, and both endpoints must render the same number.</summary>
    public sealed class Scope : StagedStatisticsFixture
    {
        [Test]
        public async Task Should_CountTheSameCasesAsThePlanDetail_When_StatisticsAreRead()
        {
            var detail = await Api.Plans(Lead).GetAsync(People.Banking, Sheet.Plan, Cancellation);

            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, null, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(detail.CaseCount, Is.EqualTo(4), "plan detail caseCount");
                Assert.That(statistics.Counts.Total, Is.EqualTo(4), "statistics counts.total");
            });
        }

        [Test]
        public async Task Should_ListALateCaseAsNotRun_When_ItWasAddedAfterTheLastRun()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, null, HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.NotRun.Select(row => row.Key), Is.EqualTo(new[] { "TC-3", "TC-4" }));
        }

        [Test]
        public async Task Should_CountACaseOnce_When_ItSitsInAnUnfinishedRun()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, null, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(statistics.Counts.Total, Is.EqualTo(4), "total");
                Assert.That(CountVector.Buckets(statistics.Counts), Is.EqualTo(4), "passed + failed + blocked + skipped + notRun");
            });
        }

        [Test]
        public async Task Should_ReportTheWholeScopeAsNotRunAndNotStale_When_ThePlanWasNeverRun()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.UntouchedPlan, null, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(statistics.Counts.Total, Is.EqualTo(3), "total");
                Assert.That(statistics.Counts.NotRun, Is.EqualTo(3), "notRun");
                Assert.That(statistics.CoveragePercent, Is.Zero, "coveragePercent");
                Assert.That(statistics.LatestExecutionAt, Is.Null, "latestExecutionAt");
                Assert.That(statistics.Stale, Is.False, "stale");
                Assert.That(statistics.Trend, Is.Empty, "trend");
            });
        }
    }

    /// <summary>Four policies, four different answers over the same rows.</summary>
    public sealed class Aggregation : StagedStatisticsFixture
    {
        [Test]
        public async Task Should_TakeEachCasesMostRecentResult_When_ThePolicyIsLatest()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST", HttpStatusCode.OK, Cancellation);

            Assert.That(CountVector.Of(statistics.Counts), Is.EqualTo(new[] { 1, 0, 1, 0, 2, 4 }));
        }

        [Test]
        public async Task Should_AnswerAsLatest_When_NoPolicyIsNamed()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, null, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(CountVector.Of(statistics.Counts), Is.EqualTo(new[] { 1, 0, 1, 0, 2, 4 }), "counts");
                Assert.That(statistics.AggregationPolicy, Is.EqualTo(AggregationPolicy.LATEST), "the policy is echoed");
            });
        }

        [Test]
        public async Task Should_CountACaseAsFailed_When_ThePolicyIsWorstAndItFailedAnywhere()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "WORST", HttpStatusCode.OK, Cancellation);

            Assert.That(CountVector.Of(statistics.Counts), Is.EqualTo(new[] { 1, 1, 0, 0, 2, 4 }));
        }

        [Test]
        public async Task Should_KeepARecordedPass_When_ThePolicyIsWorstAndOtherRowsAreUnrecorded()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "WORST", HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.Counts.Passed, Is.EqualTo(1), "case B passed wherever it was recorded");
        }

        [Test]
        public async Task Should_Refuse_When_ThePolicyIsTheRemovedBest()
        {
            var response = await Api.Plans(Lead).StatisticsRawAsync(People.Banking, Sheet.Plan, "BEST", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
                Assert.That(response.Content, Does.Contain("LATEST"));
                Assert.That(response.Content, Does.Contain("LATEST_PER_CONFIG"));
                Assert.That(response.Content, Does.Contain("WORST"));
                Assert.That(response.Content, Does.Contain("ALL"));
            });
        }

        [Test]
        public async Task Should_CountACaseOncePerConfiguration_When_ThePolicyIsLatestPerConfig()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "LATEST_PER_CONFIG", HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(statistics.Counts.Total, Is.GreaterThan(4), "cases A and B ran on two configurations");
                Assert.That(CountVector.Buckets(statistics.Counts), Is.EqualTo(statistics.Counts.Total), "the buckets add up");
            });
        }

        [Test]
        public async Task Should_CountEveryExecution_When_ThePolicyIsAll()
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, "ALL", HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(statistics.Counts.Total, Is.EqualTo(13), "total");
                Assert.That(
                    statistics.Counts.Passed + statistics.Counts.Failed + statistics.Counts.Blocked,
                    Is.EqualTo(5),
                    "rows with a verdict");
                Assert.That(statistics.Counts.NotRun, Is.EqualTo(8), "seven unrecorded rows and the case no run holds");
                Assert.That(CountVector.Buckets(statistics.Counts), Is.EqualTo(13), "the buckets add up");
            });
        }

        [Test]
        public async Task Should_GiveFourDifferentCountVectors_When_EachPolicyIsAsked()
        {
            var plans = Api.Plans(Lead);

            var answers = await Task.WhenAll(
                new[] { "LATEST", "WORST", "LATEST_PER_CONFIG", "ALL" }.Select(policy =>
                    plans.StatisticsAsync(People.Banking, Sheet.Plan, policy, HttpStatusCode.OK, Cancellation)));

            Assert.That(answers.Select(answer => string.Join(',', CountVector.Of(answer.Counts))), Is.Unique);
        }

        [TestCase("LATEST")]
        [TestCase("WORST")]
        [TestCase("LATEST_PER_CONFIG")]
        [TestCase("ALL")]
        public async Task Should_ReportTheSameCoverage_When_ThePolicyChanges(string policy)
        {
            var statistics = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, policy, HttpStatusCode.OK, Cancellation);

            Assert.That(statistics.CoveragePercent, Is.EqualTo(50.0).Within(0.01), "cases A and B of the four carry verdicts");
        }

        [Test]
        public async Task Should_NameThePoliciesAndNoType_When_ThePolicyIsUnknown()
        {
            var response = await Api.Plans(Lead).StatisticsRawAsync(People.Banking, Sheet.Plan, "AVERAGE", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
                Assert.That(response.Content, Does.Contain("LATEST"));
                Assert.That(response.Content, Does.Contain("WORST"));
                Assert.That(response.Content, Does.Contain("ALL"));
                Assert.That(response.Content, Does.Not.Contain("AggregationPolicy"), "the type name is internal");
            });
        }

        [Test]
        public async Task Should_AcceptThePolicy_When_ItIsLowerCase()
        {
            var response = await Api.Plans(Lead).StatisticsRawAsync(People.Banking, Sheet.Plan, "worst", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        }
    }

    /// <summary>The plan list's own statistics: one batched pass, agreeing with the statistics endpoint.</summary>
    public sealed class ListStatistics : StagedStatisticsFixture
    {
        [Test]
        public async Task Should_AgreeWithTheDetail_When_ThePlanListReportsPassRateAndCoverage()
        {
            var detail = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, null, HttpStatusCode.OK, Cancellation);

            var list = await Api.Plans(Lead).ListAsync(People.Banking, false, HttpStatusCode.OK, Cancellation);

            var row = list.Single(plan => plan.Id == Sheet.Plan);
            Assert.Multiple(() =>
            {
                Assert.That(row.PassRate, Is.EqualTo(25.0).Within(1e-9), "list passRate");
                Assert.That(detail.Counts.Passed, Is.EqualTo(1), "detail passed");
                Assert.That(detail.Counts.Total, Is.EqualTo(4), "detail total");
                Assert.That(row.Coverage, Is.EqualTo(50.0).Within(1e-9), "list coverage");
                Assert.That(detail.CoveragePercent, Is.EqualTo(50.0).Within(1e-9), "detail coveragePercent");
            });
        }

        [Test]
        public async Task Should_HaveANullPassRateAndZeroCoverage_When_ThePlanWasNeverRun()
        {
            var list = await Api.Plans(Lead).ListAsync(People.Banking, false, HttpStatusCode.OK, Cancellation);

            var row = list.Single(plan => plan.Id == Sheet.UntouchedPlan);
            Assert.Multiple(() =>
            {
                Assert.That(row.PassRate, Is.Null, "passRate: 0 would say every case failed");
                Assert.That(row.Coverage, Is.Zero, "coverage: the denominator exists and nothing is covered");
            });
        }

        [Test]
        public async Task Should_HaveNullCoverageAndPassRate_When_TheScopeIsEmpty()
        {
            var list = await Api.Plans(Lead).ListAsync(People.Banking, false, HttpStatusCode.OK, Cancellation);

            var row = list.Single(plan => plan.Id == Sheet.EmptyPlan);
            Assert.Multiple(() =>
            {
                Assert.That(row.Coverage, Is.Null, "coverage");
                Assert.That(row.PassRate, Is.Null, "passRate");
            });
        }

        [Test]
        public async Task Should_CountDeclaredAndMetCriteria_When_ThePlanListIsRead()
        {
            var detail = await Api.Plans(Lead)
                .StatisticsAsync(People.Banking, Sheet.Plan, null, HttpStatusCode.OK, Cancellation);

            var list = await Api.Plans(Lead).ListAsync(People.Banking, false, HttpStatusCode.OK, Cancellation);

            var row = list.Single(plan => plan.Id == Sheet.Plan);
            Assert.Multiple(() =>
            {
                Assert.That(detail.ExitCriteria.Select(criterion => criterion.Met), Is.EqualTo(new bool?[] { true, null }), "detail met");
                Assert.That(row.ExitCriteriaTotal, Is.EqualTo(2), "exitCriteriaTotal");
                Assert.That(row.ExitCriteriaMet, Is.EqualTo(1), "a criterion nobody evaluated is not met");
            });
        }

        [Test]
        public async Task Should_ReportZeroOfZeroCriteria_When_ThePlanDeclaresNone()
        {
            var list = await Api.Plans(Lead).ListAsync(People.Banking, false, HttpStatusCode.OK, Cancellation);

            var row = list.Single(plan => plan.Id == Sheet.EmptyPlan);
            Assert.Multiple(() =>
            {
                Assert.That(row.ExitCriteriaMet, Is.Zero, "exitCriteriaMet");
                Assert.That(row.ExitCriteriaTotal, Is.Zero, "exitCriteriaTotal");
            });
        }
    }
}
