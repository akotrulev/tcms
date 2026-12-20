using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

public static partial class ExecutionEndpointTests
{
    /// <summary>The scope expands and dedupes, and what is not computed says so.</summary>
    public sealed class Plans : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_CountTwoCases_When_ThreeScopeLinesNameTwo()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Plans(Lead).GetRawAsync(People.Banking, sheet.Plan, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<TestPlan>(response).CaseCount, Is.EqualTo(2));
        }

        [Test]
        public async Task Should_CountOneCase_When_AScopedCaseIsSoftDeleted()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Seed.SoftDeleteCaseAsync(People.Acme, Cases.CaseB, Cancellation);

            var response = await Api.Plans(Lead).GetRawAsync(People.Banking, sheet.Plan, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<TestPlan>(response).CaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Should_ServeTheExitCriteriaAsUnevaluatedPredicates_When_ThePlanIsRead()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Plans(Lead).GetRawAsync(People.Banking, sheet.Plan, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var criteria = ApiClient.Deserialize<TestPlan>(response).ExitCriteria;
            Assert.That(criteria, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(criteria[0].Metric, Is.EqualTo("pass_rate"));
                Assert.That(criteria[0].Op, Is.EqualTo(">="));
                Assert.That(criteria[0].Value, Is.EqualTo(95.0));
                Assert.That(
                    new ServedJson(ApiClient.Body(response)).NullNamesOfElementAt("exitCriteria", 0),
                    Does.Contain("met"),
                    "nothing evaluates a criterion here, and false would claim it had been checked and failed");
            });
        }

        [Test]
        public async Task Should_MeasurePassRateAndCoverageOverTheScope_When_OneOfTwoCasesHasPassed()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Plans(Lead).GetRawAsync(People.Banking, sheet.Plan, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var plan = ApiClient.Deserialize<TestPlan>(response);
            Assert.Multiple(() =>
            {
                Assert.That(plan.PassRate, Is.EqualTo(50.0));
                Assert.That(plan.Coverage, Is.EqualTo(50.0));
            });
        }

        [Test]
        public async Task Should_ServeTheProjectsConfigurationsDefaultFirst_When_ThePlanIsRead()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Plans(Lead).GetRawAsync(People.Banking, sheet.Plan, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var configurations = ApiClient.Deserialize<TestPlan>(response).Configurations;
            Assert.That(configurations, Is.Not.Empty);
            Assert.That(configurations[0].IsDefault, Is.True);
        }

        [Test]
        public async Task Should_ListOnlyThisProjectsPlans_When_PlansAreListed()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Plans(Lead).ListRawAsync(People.Banking, false, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<List<TestPlan>>(response).Select(plan => plan.Id), Is.EqualTo(new[] { sheet.Plan }));
        }
    }

    /// <summary>A run's counts, filters and checklist.</summary>
    public sealed class Runs : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_TallyTheCountsByStatusKind_When_TheRunIsRead()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var run = await Api.Runs(Lead).GetAsync(People.Banking, sheet.Run, HttpStatusCode.OK, Cancellation);

            Assert.That(run.Counts, Is.EqualTo(new ResultCounts(passed: 1, failed: 0, blocked: 0, skipped: 0, notRun: 1, total: 2)));
        }

        [Test]
        public async Task Should_ResolveThePlanKeyAndConfiguration_When_TheRunIsRead()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Runs(Lead).GetRawAsync(People.Banking, sheet.Run, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var run = ApiClient.Deserialize<TestRunDetail>(response);
            Assert.Multiple(() =>
            {
                Assert.That(run.PlanKey, Is.EqualTo("TP-1"));
                Assert.That(run.Configuration.Name, Is.EqualTo("Default"));
                Assert.That(new ServedJson(ApiClient.Body(response)).NamesAt("configuration"), Does.Contain("attributes"));
                Assert.That(run.Configuration.Attributes, Is.Not.Null);
            });
        }

        [Test]
        public async Task Should_OrderTheChecklistByCaseKey_When_TheRunIsRead()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var run = await Api.Runs(Lead).GetAsync(People.Banking, sheet.Run, HttpStatusCode.OK, Cancellation);

            Assert.That(run.Executions.Select(row => row.Id), Is.EqualTo(new[] { sheet.ExecA, sheet.ExecB }));
        }

        [Test]
        public async Task Should_ListThatPlansRuns_When_PlanIdNarrows()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Runs(Lead)
                .ListFilteredRawAsync(People.Banking, Cancellation, ("planId", sheet.Plan.ToString("D")));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(
                ApiClient.Deserialize<List<TestRun>>(response).Select(run => run.Id),
                Is.EquivalentTo(new[] { sheet.Run, sheet.OldRun, sheet.FreshRun }));
        }

        [Test]
        public async Task Should_Answer200WithNothing_When_PlanIdNamesAnotherProjectsPlan()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Runs(Lead)
                .ListFilteredRawAsync(People.Banking, Cancellation, ("planId", sheet.MobilePlan.ToString("D")));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<List<TestRun>>(response), Is.Empty);
        }

        [Test]
        public async Task Should_ListOneRelease_When_ReleaseVersionNarrows()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Runs(Lead).ListFilteredRawAsync(People.Banking, Cancellation, ("releaseVersion", "4.3.0"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<List<TestRun>>(response).Select(run => run.Id), Is.EqualTo(new[] { sheet.Run }));
        }

        [Test]
        public async Task Should_ApplyNoFilter_When_ReleaseVersionIsEmpty()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Runs(Lead).ListFilteredRawAsync(People.Banking, Cancellation, ("releaseVersion", string.Empty));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(
                ApiClient.Deserialize<List<TestRun>>(response).Select(run => run.Id),
                Is.EquivalentTo(new[] { sheet.Run, sheet.OldRun, sheet.FreshRun, sheet.GherkinRun }));
        }

        [Test]
        public async Task Should_ServeNullsAndNoDefects_When_AnExecutionHasNotRun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Runs(Lead).GetRawAsync(People.Banking, sheet.Run, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var first = ApiClient.Deserialize<TestRunDetail>(response).Executions[0];
            Assert.Multiple(() =>
            {
                Assert.That(first.Id, Is.EqualTo(sheet.ExecA));
                Assert.That(
                    new ServedJson(ApiClient.Body(response)).NullNamesOfElementAt("executions", 0),
                    Is.SupersetOf(new[] { "status", "executedBy", "executedAt", "assignee" }));
                Assert.That(first.Defects, Is.Empty);
            });
        }
    }

    /// <summary>The project's environments, readable by everyone who reads the project.</summary>
    public sealed class Configurations : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_ListTheSeededDefaultFirst_When_AReaderReads()
        {
            var response = await Api.Runs(Reader).ConfigurationsRawAsync(People.Banking, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var configurations = ApiClient.Deserialize<List<Configuration>>(response);
            Assert.That(configurations, Is.Not.Empty);
            Assert.That(configurations[0].IsDefault, Is.True);
        }

        [Test]
        public async Task Should_Answer404_When_AMemberHoldsNoGrant()
        {
            var refused = await Api.Runs(NoGrant).ConfigurationsRawAsync(People.Banking, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheOtherCompanyReads()
        {
            var refused = await Api.Runs(Outsider).ConfigurationsRawAsync(People.Banking, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }

        [Test]
        public async Task Should_Answer401_When_TheReadCarriesNoToken()
        {
            var refused = await Api.Runs(string.Empty).ConfigurationsRawAsync(People.Banking, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    /// <summary>The quarantine badge, on the checklist and on the execution it opens.</summary>
    public sealed class QuarantineBadge : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_ServeFalseOnEveryRow_When_NothingIsQuarantined()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Runs(Lead).GetRawAsync(People.Banking, sheet.Run, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var served = new ServedJson(ApiClient.Body(response));
            Assert.Multiple(() =>
            {
                Assert.That(served.NamesOfElementAt("executions", 0), Does.Contain("quarantined"));
                Assert.That(served.NamesOfElementAt("executions", 1), Does.Contain("quarantined"));
                Assert.That(
                    ApiClient.Deserialize<TestRunDetail>(response).Executions.Select(row => row.Quarantined),
                    Is.EqualTo(new[] { false, false }));
            });
        }

        [Test]
        public async Task Should_BadgeTheRowAndTheExecution_When_TheCaseIsQuarantined()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Seed.CaseFlakeAsync(People.Acme, People.Banking, Cases.CaseA, FlakeRow.QuarantinedOnly(People.Lead), Cancellation);

            var run = await Api.Runs(Lead).GetAsync(People.Banking, sheet.Run, HttpStatusCode.OK, Cancellation);
            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(run.Executions.Single(row => row.Id == sheet.ExecA).Quarantined, Is.True);
                Assert.That(execution.Quarantined, Is.True);
            });
        }

        [Test]
        public async Task Should_BadgeThatCaseInEveryRunAndNoOther_When_ACaseIsQuarantined()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Seed.CaseFlakeAsync(People.Acme, People.Banking, Cases.CaseA, FlakeRow.QuarantinedOnly(People.Lead), Cancellation);

            var run = await Api.Runs(Lead).GetAsync(People.Banking, sheet.Run, HttpStatusCode.OK, Cancellation);
            var older = await Api.Runs(Lead).GetAsync(People.Banking, sheet.OldRun, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(run.Executions.Single(row => row.Id == sheet.ExecA).Quarantined, Is.True);
                Assert.That(run.Executions.Single(row => row.Id == sheet.ExecB).Quarantined, Is.False);
                Assert.That(older.Executions.Single(row => row.Id == sheet.ExecOld).Quarantined, Is.True);
            });
        }

        [Test]
        public async Task Should_KeepTheRowAndTakeAVerdict_When_TheCaseIsQuarantined()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Seed.CaseFlakeAsync(People.Acme, People.Banking, Cases.CaseA, FlakeRow.QuarantinedOnly(People.Lead), Cancellation);

            var run = await Api.Runs(Lead).GetAsync(People.Banking, sheet.Run, HttpStatusCode.OK, Cancellation);
            var recorded = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed, "Ran it anyway"), "0", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(run.Executions, Has.Count.EqualTo(2));
                Assert.That(run.Counts.Total, Is.EqualTo(2));
                Assert.That(recorded.StatusCode, Is.EqualTo(HttpStatusCode.OK), recorded.Content);
            });
        }
    }
}
