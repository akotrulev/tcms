using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

public static partial class ExecutionEndpointTests
{
    /// <summary>One coalesced notice that results moved, however many verdicts. The recorded row, never its delivery.</summary>
    public sealed class ResultsChangedEvent : ExecutionEndpointFixture
    {
        private const string ResultsChanged = "execution.results_changed";

        [Test]
        public async Task Should_RecordOnePendingEventAboutNoRow_When_AVerdictIsRecorded()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = (await RunRows.OutboxAsync(People.Acme, Cancellation)).Select(row => row.Id).ToHashSet();

            await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", HttpStatusCode.OK, Cancellation);

            var written = (await RunRows.OutboxAsync(People.Acme, Cancellation)).Where(row => !mark.Contains(row.Id)).ToList();
            Assert.That(written, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(written[0].EventType, Is.EqualTo(ResultsChanged));
                Assert.That(written[0].Status, Is.EqualTo("PENDING"));
                Assert.That(written[0].Attempts, Is.Zero);
                Assert.That(written[0].AggregateId, Is.Null, "a coalesced event stands for every change since the last delivery");
            });
        }

        [Test]
        public async Task Should_StillHoldOneEvent_When_ASecondVerdictFollows()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = (await RunRows.OutboxAsync(People.Acme, Cancellation)).Select(row => row.Id).ToHashSet();
            await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", HttpStatusCode.OK, Cancellation);

            await Api.Runs(Lead).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecB, ResultBodies.Verdict(sheet.Failed, "amended"), null, HttpStatusCode.OK, Cancellation);

            Assert.That(
                (await RunRows.OutboxAsync(People.Acme, Cancellation)).Where(row => !mark.Contains(row.Id)).Select(row => row.EventType),
                Is.EqualTo(new[] { ResultsChanged }));
        }
    }

    /// <summary>Recording a first result and amending one, the permissions of each, and what the audit keeps.</summary>
    public sealed class Recording : ExecutionEndpointFixture
    {
        private const string NoRecording = "You do not have permission to record results in this project.";

        [Test]
        public async Task Should_AnswerTheWholeExecutionAtItsNewVersion_When_AnEngineerRecordsAFirstResult()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var execution = await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed, "Worked"), "0", HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(execution.Status?.Kind, Is.EqualTo(StatusKind.PASSED));
                Assert.That(execution.Comment, Is.EqualTo("Worked"));
                Assert.That(execution.ExecutedBy?.Id, Is.EqualTo(People.Engineer));
                Assert.That(execution.LockVersion, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_MoveTheRunsCounts_When_AResultIsRecorded()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Failed), "0", HttpStatusCode.OK, Cancellation);

            var run = await Api.Runs(Lead).GetAsync(People.Banking, sheet.Run, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(run.Counts.Failed, Is.EqualTo(1));
                Assert.That(run.Counts.NotRun, Is.Zero);
            });
        }

        [Test]
        public async Task Should_Answer200_When_AnEngineerAmends()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var amended = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecB, ResultBodies.Verdict(sheet.Failed), "0", Cancellation);

            Assert.That(amended.StatusCode, Is.EqualTo(HttpStatusCode.OK), amended.Content);
            Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecB, Cancellation), Is.EqualTo("FAILED"));
        }

        [Test]
        public async Task Should_RefuseAnAmendAndAFirstRecordInDifferentSentences_When_AViewerWrites()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var amend = await Api.Runs(Viewer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecB, ResultBodies.Verdict(sheet.Failed), "0", Cancellation);
            var first = await Api.Runs(Viewer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(amend.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), amend.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(
                    ApiClient.Deserialize<Problem>(amend).Detail,
                    Is.EqualTo("A result has already been recorded here, and you do not have permission to change one."));
                Assert.That(ApiClient.Deserialize<Problem>(first).Detail, Is.EqualTo(NoRecording));
                Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecB, Cancellation), Is.EqualTo("PASSED"));
            });
        }

        [Test]
        public async Task Should_LetAnEngineerRecordAFirstResult_When_TheExecutionHasNone()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var recorded = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(recorded.StatusCode, Is.EqualTo(HttpStatusCode.OK), recorded.Content);
        }

        [Test]
        public async Task Should_AuditWhatItChangedFrom_When_ALeadAmends()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);

            var amended = await Api.Runs(Lead).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecB, ResultBodies.Verdict(sheet.Failed, "Re-checked"), "0", Cancellation);

            Assert.That(amended.StatusCode, Is.EqualTo(HttpStatusCode.OK), amended.Content);
            var audit = (await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation)).Single(row => row.Action == "execution.amended");
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecB, Cancellation), Is.EqualTo("FAILED"));
                Assert.That(audit.ChangeString("from"), Is.EqualTo("Passed"));
                Assert.That(audit.ChangeString("to"), Is.EqualTo("Failed"));
            });
        }

        [Test]
        public async Task Should_AuditExecutionRecordedWithTheCaseKey_When_AFirstResultIsRecorded()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);

            await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", HttpStatusCode.OK, Cancellation);

            var audit = (await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation)).Single(row => row.Action == "execution.recorded");
            Assert.Multiple(() =>
            {
                Assert.That(audit.Change("from"), Is.EqualTo("null"));
                Assert.That(audit.ChangeString("to"), Is.EqualTo("Passed"));
                Assert.That(audit.ChangeString("case"), Is.EqualTo("TC-1"));
            });
        }

        [Test]
        public async Task Should_Answer403AndWriteNothing_When_AViewerRecords()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);

            var refused = await Api.Runs(Viewer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Is.EqualTo(NoRecording));
                Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecA, Cancellation), Is.Null);
                Assert.That(await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation), Is.Empty);
            });
        }

        [Test]
        public async Task Should_NameNoPermissionKey_When_ARecordIsRefused()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var first = await Api.Runs(Viewer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);
            var amend = await Api.Runs(Viewer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecB, ResultBodies.Verdict(sheet.Failed), "0", Cancellation);
            var robot = await Api.Runs(Robot).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(
                new[] { first.StatusCode, amend.StatusCode, robot.StatusCode },
                Is.All.EqualTo(HttpStatusCode.Forbidden),
                $"{first.Content} {amend.Content} {robot.Content}");
            Assert.That(
                new[] { first, amend, robot }.Select(refused => ApiClient.Deserialize<Problem>(refused).Detail),
                Has.All.Not.Contain("result:").And.All.Not.Contain("run:"));
        }

        [Test]
        public async Task Should_Answer403AndWriteNothing_When_AnAutomationServiceRecordsByHand()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);

            var refused = await Api.Runs(Robot).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecA, Cancellation), Is.Null);
                Assert.That(await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation), Is.Empty);
            });
        }

        [Test]
        public async Task Should_PointTheRobotAtIngestionAndNotTheViewer_When_BothAreRefused()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var robot = await Api.Runs(Robot).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);
            var viewer = await Api.Runs(Viewer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(robot.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), robot.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(robot).Detail, Does.Contain("ingestion"));
                Assert.That(ApiClient.Deserialize<Problem>(viewer).Detail, Is.EqualTo(NoRecording));
            });
        }

        [Test]
        public async Task Should_Answer403_When_AViewerSendsAStatusThatDoesNotExist()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Viewer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(Ids.NewId()), "0", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "a 400 would probe the vocabulary: " + refused.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheExecutionIsUnreachableThoughTheCallerMayWrite()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Lead).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecOld, ResultBodies.Verdict(sheet.Passed), null, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }

        [Test]
        public async Task Should_Answer401_When_ARecordCarriesNoToken()
        {
            var refused = await Api.Runs(string.Empty).RecordRawAsync(
                People.Banking, Ids.NewId(), Ids.NewId(), ResultBodies.Verdict(Ids.NewId()), null, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    /// <summary><c>If-Match</c> and the payload.</summary>
    public sealed class Preconditions : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_Answer409NamingTheExecution_When_IfMatchIsStale()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var stale = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "7", Cancellation);

            Assert.That(stale.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), stale.Content);
            var problem = ApiClient.Deserialize<Problem>(stale);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(problem.Title, Is.EqualTo("Someone else recorded a result first"));
                Assert.That(problem.Detail, Does.Contain("Reload the execution"));
                Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecA, Cancellation), Is.Null);
            });
        }

        [Test]
        public async Task Should_RefuseTheSecondSave_When_BothTestersReadVersionZero()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var mine = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed, "Mine"), "0", Cancellation);
            var theirs = await Api.Runs(Lead).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Failed, "Theirs"), "0", Cancellation);

            Assert.That(mine.StatusCode, Is.EqualTo(HttpStatusCode.OK), mine.Content);
            Assert.That(theirs.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), theirs.Content);
            Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecA, Cancellation), Is.EqualTo("PASSED"));
        }

        [Test]
        public async Task Should_Answer200_When_NoIfMatchIsSent()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var recorded = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), null, Cancellation);

            Assert.That(recorded.StatusCode, Is.EqualTo(HttpStatusCode.OK), recorded.Content);
        }

        [Test]
        public async Task Should_Answer400OnIfMatch_When_IfMatchIsMalformed()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "v3", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("If-Match"));
        }

        [Test]
        public async Task Should_Answer400OnStatusId_When_StatusIdIsMissing()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(null, "just a note"), "0", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("statusId"));
        }

        [Test]
        public async Task Should_Answer400OnStatusId_When_TheStatusIsASiblingProjects()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var foreign = await RunRows.StatusIdAsync(People.Acme, People.Mobile, "PASSED", Cancellation);

            var refused = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(foreign), "0", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("statusId"));
            Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecA, Cancellation), Is.Null);
        }

        [Test]
        public async Task Should_Answer400AndStoreNothing_When_AStepIsNotInThePinnedVersion()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var body = ResultBodies.WithSteps(sheet.Passed, ResultBodies.Step(Ids.NewId(), sheet.Passed));

            var refused = await Api.Runs(Engineer).RecordRawAsync(People.Banking, sheet.Run, sheet.ExecA, body, "0", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("stepResults"));
            Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecA, Cancellation), Is.Null);
        }
    }

    /// <summary>Step verdicts written, read back and amended.</summary>
    public sealed class Steps : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_MergeTheVerdictsIntoThePinnedSteps_When_StepResultsAreRecorded()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var steps = await new ExecutionFlow(Api, Cancellation).StepIdsAsync(Lead, People.Banking, sheet.Run, sheet.ExecA);
            var body = ResultBodies.WithSteps(
                sheet.Failed,
                ResultBodies.Step(steps[0], sheet.Passed),
                ResultBodies.Step(steps[1], sheet.Failed, "Balance was 45.00"));

            var recorded = await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, body, "0", HttpStatusCode.OK, Cancellation);

            Assert.That(recorded.Steps, Has.Count.EqualTo(2));
            Assert.Multiple(() =>
            {
                Assert.That(recorded.Steps[0].StatusId, Is.EqualTo(sheet.Passed));
                Assert.That(recorded.Steps[1].Comment, Is.EqualTo("Balance was 45.00"));
                Assert.That(recorded.Steps[1].Action, Is.EqualTo("Submit"));
            });
        }

        [Test]
        public async Task Should_UpdateTheStoredRow_When_TheSameStepIsSavedTwice()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var steps = await new ExecutionFlow(Api, Cancellation).StepIdsAsync(Lead, People.Banking, sheet.Run, sheet.ExecA);
            var first = ResultBodies.WithSteps(sheet.Passed, ResultBodies.Step(steps[0], sheet.Passed));
            await Api.Runs(Lead).RecordAsync(People.Banking, sheet.Run, sheet.ExecA, first, "0", HttpStatusCode.OK, Cancellation);
            var second = ResultBodies.WithSteps(sheet.Failed, ResultBodies.Step(steps[0], sheet.Failed));

            var amended = await Api.Runs(Lead).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, second, "1", HttpStatusCode.OK, Cancellation);

            Assert.That(amended.Steps[0].StatusId, Is.EqualTo(sheet.Failed));
            Assert.That(await RunRows.StepResultCountAsync(People.Acme, sheet.ExecA, Cancellation), Is.EqualTo(1));
        }

        [Test]
        public async Task Should_CarryKeywordDocStringAndTableToTheChecklist_When_TheCaseIsGherkin()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var gherkin = await new ExecutionFlow(Api, Cancellation)
                .GherkinCaseAsync(Lead, People.Banking, World.Suites.Refunds, "Refund rounding");
            var execution = await Sheets.ExecutionAsync(People.Acme, People.Banking, sheet.GherkinRun, gherkin, null, Cancellation);

            var response = await Api.Runs(Lead).ExecutionRawAsync(People.Banking, sheet.GherkinRun, execution, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var steps = ApiClient.Deserialize<TestExecution>(response).Steps;
            Assert.That(steps, Has.Count.EqualTo(3));
            Assert.Multiple(() =>
            {
                Assert.That(steps[0].Keyword, Is.EqualTo(StepKeyword.GIVEN));
                Assert.That(steps[0].DocString, Is.EqualTo("settled at 10.01 EUR, card ending 4242"));
                Assert.That(steps[1].DataTable?[1][1], Is.EqualTo("5.01"));
                Assert.That(
                    new ServedJson(ApiClient.Body(response)).NullNamesOfElementAt("steps", 2),
                    Does.Contain("docString"),
                    "present and null: a step with no block argument must not render the previous step's");
            });
        }

        [Test]
        public async Task Should_StillServeAnUnmarkedStep_When_OnlyOneStepIsMarked()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var steps = await new ExecutionFlow(Api, Cancellation).StepIdsAsync(Lead, People.Banking, sheet.Run, sheet.ExecA);
            var body = ResultBodies.WithSteps(sheet.Passed, ResultBodies.Step(steps[0], sheet.Passed));
            await Api.Runs(Lead).RecordAsync(People.Banking, sheet.Run, sheet.ExecA, body, "0", HttpStatusCode.OK, Cancellation);

            var response = await Api.Runs(Lead).ExecutionRawAsync(People.Banking, sheet.Run, sheet.ExecA, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<TestExecution>(response).Steps, Has.Count.EqualTo(2));
            Assert.That(new ServedJson(ApiClient.Body(response)).NullNamesOfElementAt("steps", 1), Does.Contain("statusId"));
        }
    }
}
