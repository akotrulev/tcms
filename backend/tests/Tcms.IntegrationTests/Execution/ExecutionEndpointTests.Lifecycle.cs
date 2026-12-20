using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

public static partial class ExecutionEndpointTests
{
    /// <summary>A run starts by itself, ends deliberately, and is frozen once ended.</summary>
    public sealed class Lifecycle : ExecutionEndpointFixture
    {
        private const string Ended = "This run has ended";

        [Test]
        public async Task Should_StampCompletedAtAndAuditBothEnds_When_ALeadCompletesARun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);

            var completed = await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            var row = await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation);
            var audit = (await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation)).Single(entry => entry.Action == "run.closed");
            Assert.Multiple(() =>
            {
                Assert.That(completed.Status, Is.EqualTo(TestRunStatus.COMPLETED));
                Assert.That(row.Status, Is.EqualTo("COMPLETED"));
                Assert.That(row.CompletedAt, Is.Not.Null);
                Assert.That(row.StartedAt, Is.Not.Null, "ending a run does not un-start it");
                Assert.That(audit.ChangeString("from"), Is.EqualTo("IN_PROGRESS"));
                Assert.That(audit.ChangeString("to"), Is.EqualTo("COMPLETED"));
            });
        }

        [Test]
        public async Task Should_Answer200_When_AnEngineerCompletesARun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            await Api.Runs(Engineer)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            Assert.That((await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation)).Status, Is.EqualTo("COMPLETED"));
        }

        [Test]
        public async Task Should_Answer403AndLeaveTheRun_When_AReaderCompletesIt()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Reader)
                .SetStatusRawAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(
                    ApiClient.Deserialize<Problem>(refused).Detail,
                    Is.EqualTo("You do not have permission to end or reopen runs in this project."));
                Assert.That((await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation)).Status, Is.EqualTo("IN_PROGRESS"));
            });
        }

        [Test]
        public async Task Should_StillLetAnEngineerRecord_When_TheRunIsRunning()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var recorded = await Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(recorded.StatusCode, Is.EqualTo(HttpStatusCode.OK), recorded.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheRunIsUnreachable()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var body = RunBodies.Status("COMPLETED");

            var ungranted = await Api.Runs(NoGrant).SetStatusRawAsync(People.Banking, sheet.Run, body, Cancellation);
            var otherClient = await Api.Runs(Outsider).SetStatusRawAsync(People.Banking, sheet.Run, body, Cancellation);
            var sibling = await Api.Runs(Lead).SetStatusRawAsync(People.Banking, sheet.MobileRun, body, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "no grant: " + ungranted.Content);
                Assert.That(otherClient.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "other client: " + otherClient.Content);
                Assert.That(sibling.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "sibling project: " + sibling.Content);
            });
        }

        [Test]
        public async Task Should_Answer409_When_ARunWithNoResultIsCompleted()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Lead)
                .SetStatusRawAsync(People.Banking, sheet.FreshRun, RunBodies.Status("COMPLETED"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(
                    ApiClient.Deserialize<Problem>(refused).Detail,
                    Does.Contain("Nothing has been recorded").And.Contain("Abort it instead"));
                Assert.That((await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation)).Status, Is.EqualTo("NOT_STARTED"));
            });
        }

        [Test]
        public async Task Should_EndItWithoutAStart_When_ARunWithNoResultIsAborted()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.FreshRun, RunBodies.Status("ABORTED"), HttpStatusCode.OK, Cancellation);

            var row = await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(row.Status, Is.EqualTo("ABORTED"));
                Assert.That(row.CompletedAt, Is.Not.Null);
                Assert.That(row.StartedAt, Is.Null);
            });
        }

        [Test]
        public async Task Should_Answer409_When_ACompletedRunIsAborted()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            var refused = await Api.Runs(Lead)
                .SetStatusRawAsync(People.Banking, sheet.Run, RunBodies.Status("ABORTED"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("Reopen it"));
                Assert.That((await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation)).Status, Is.EqualTo("COMPLETED"));
            });
        }

        [Test]
        public async Task Should_ClearCompletedAtAndKeepStartedAt_When_ACompletedRunIsReopened()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("IN_PROGRESS"), HttpStatusCode.OK, Cancellation);

            var row = await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation);
            var audit = await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(row.Status, Is.EqualTo("IN_PROGRESS"));
                Assert.That(row.CompletedAt, Is.Null);
                Assert.That(row.StartedAt, Is.Not.Null);
                Assert.That(audit.Select(entry => entry.Action), Does.Contain("run.reopened"));
            });
        }

        [Test]
        public async Task Should_ReturnItToNotStarted_When_ARunThatNeverRanIsReopened()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.FreshRun, RunBodies.Status("ABORTED"), HttpStatusCode.OK, Cancellation);

            var reopened = await Api.Runs(Lead).SetStatusAsync(
                People.Banking, sheet.FreshRun, RunBodies.Status("IN_PROGRESS"), HttpStatusCode.OK, Cancellation);

            var row = await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(reopened.Status, Is.EqualTo(TestRunStatus.NOT_STARTED));
                Assert.That(row, Is.EqualTo(new RunLifecycleRow("NOT_STARTED", null, null)));
            });
        }

        [Test]
        public async Task Should_WriteNothing_When_TheStatusAlreadyHolds()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            var body = RunBodies.Status("COMPLETED");
            await Api.Runs(Lead).SetStatusAsync(People.Banking, sheet.Run, body, HttpStatusCode.OK, Cancellation);
            var first = await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation);

            await Api.Runs(Lead).SetStatusAsync(People.Banking, sheet.Run, body, HttpStatusCode.OK, Cancellation);

            var audit = await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(
                    (await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation)).CompletedAt, Is.EqualTo(first.CompletedAt));
                Assert.That(audit.Count(entry => entry.Action == "run.closed"), Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_Answer400OnStatus_When_TheStatusIsUnknown()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Lead)
                .SetStatusRawAsync(People.Banking, sheet.Run, RunBodies.Status("CLOSED"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.FieldErrors(refused, "status"), Has.Some.Contains("NOT_STARTED, IN_PROGRESS, COMPLETED or ABORTED"));
        }

        [Test]
        public async Task Should_StartTheRunAtTheResultsInstant_When_ItsFirstResultIsRecorded()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            var before = await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation);

            var recorded = await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.FreshRun, sheet.FreshExec, ResultBodies.Verdict(sheet.Passed), "0", HttpStatusCode.OK, Cancellation);

            var row = await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation);
            var audit = await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(before.Status, Is.EqualTo("NOT_STARTED"));
                Assert.That(row.Status, Is.EqualTo("IN_PROGRESS"));
                Assert.That(row.StartedAt, Is.EqualTo(recorded.ExecutedAt));
                Assert.That(audit.Count(entry => entry.Action == "run.started"), Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_KeepTheStartAndAuditItOnce_When_ASecondResultFollows()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.FreshRun, sheet.FreshExec, ResultBodies.Verdict(sheet.Passed), "0", HttpStatusCode.OK, Cancellation);
            var first = await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation);

            await Api.Runs(Lead).RecordAsync(
                People.Banking, sheet.FreshRun, sheet.FreshExec, ResultBodies.Verdict(sheet.Failed), "1", HttpStatusCode.OK, Cancellation);

            var audit = await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(
                    (await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation)).StartedAt, Is.EqualTo(first.StartedAt));
                Assert.That(audit.Count(entry => entry.Action == "run.started"), Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_LeaveTheStartAlone_When_AResultIsRecordedInARunningRun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            var before = await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation);

            await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", HttpStatusCode.OK, Cancellation);

            var audit = await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That((await RunRows.LifecycleAsync(People.Acme, sheet.Run, Cancellation)).StartedAt, Is.EqualTo(before.StartedAt));
                Assert.That(audit.Select(entry => entry.Action), Does.Not.Contain("run.started"));
            });
        }

        [Test]
        public async Task Should_LeaveTheRunCompleted_When_ItIsClosedWhileAResultIsInFlight()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            await using var close = await RunRowLock.HoldAsync(
                Suite.OwnerConnectionString,
                People.Acme,
                sheet.FreshRun,
                "UPDATE test_run SET status = 'COMPLETED', completed_at = now() WHERE id = @run",
                Cancellation);

            var recording = Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.FreshRun, sheet.FreshExec, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);
            await close.AwaitWaitersAsync(1, recording, Cancellation);
            await close.CommitAsync(Cancellation);
            var recorded = await recording;

            Assert.That(recorded.StatusCode, Is.EqualTo(HttpStatusCode.OK), recorded.Content);
            var row = await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation);
            var audit = await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(row.Status, Is.EqualTo("COMPLETED"));
                Assert.That(row.CompletedAt, Is.Not.Null);
                Assert.That(row.StartedAt, Is.Null);
                Assert.That(audit.Select(entry => entry.Action), Does.Not.Contain("run.started"));
            });
        }

        [Test]
        public async Task Should_StartTheRunOnce_When_TwoFirstResultsArriveTogether()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var second = await Sheets.ExecutionAsync(People.Acme, People.Banking, sheet.FreshRun, Cases.CaseB, null, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            await using var holder = await RunRowLock.HoldAsync(
                Suite.OwnerConnectionString,
                People.Acme,
                sheet.FreshRun,
                "SELECT id FROM test_run WHERE id = @run FOR NO KEY UPDATE",
                Cancellation);

            var engineers = Api.Runs(Engineer).RecordRawAsync(
                People.Banking, sheet.FreshRun, sheet.FreshExec, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);
            var leads = Api.Runs(Lead).RecordRawAsync(
                People.Banking, sheet.FreshRun, second, ResultBodies.Verdict(sheet.Failed), "0", Cancellation);
            await holder.AwaitWaitersAsync(2, Task.WhenAll(engineers, leads), Cancellation);
            await holder.CommitAsync(Cancellation);
            var answers = await Task.WhenAll(engineers, leads);

            Assert.That(
                answers.Select(answer => answer.StatusCode),
                Is.All.EqualTo(HttpStatusCode.OK),
                $"{answers[0].Content} {answers[1].Content}");
            var audit = await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation);
            Assert.That(audit.Count(entry => entry.Action == "run.started"), Is.EqualTo(1));
        }

        [Test]
        public async Task Should_KeepTheStart_When_ARunIsEndedByARequestThatReadItUnstarted()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await using var start = await RunRowLock.HoldAsync(
                Suite.OwnerConnectionString,
                People.Acme,
                sheet.FreshRun,
                "UPDATE test_run SET status = 'IN_PROGRESS', started_at = now() WHERE id = @run",
                Cancellation);

            var ending = Api.Runs(Lead)
                .SetStatusRawAsync(People.Banking, sheet.FreshRun, RunBodies.Status("ABORTED"), Cancellation);
            await start.AwaitWaitersAsync(1, ending, Cancellation);
            await start.CommitAsync(Cancellation);
            var ended = await ending;

            Assert.That(ended.StatusCode, Is.EqualTo(HttpStatusCode.OK), ended.Content);
            var row = await RunRows.LifecycleAsync(People.Acme, sheet.FreshRun, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(row.Status, Is.EqualTo("ABORTED"));
                Assert.That(row.StartedAt, Is.Not.Null, "a run that ran has a start, whatever the closing request had read");
            });
        }

        [Test]
        public async Task Should_Answer409AndKeepNoVerdict_When_AResultArrivesForAClosedRun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            var refused = await Api.Runs(Lead).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain(Ended));
                Assert.That(await RunRows.VerdictKindAsync(People.Acme, sheet.ExecA, Cancellation), Is.Null);
            });
        }

        [Test]
        public async Task Should_Answer409_When_EvidenceIsAttachedToAClosedRun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            var refused = await Api.Runs(Engineer).AttachEvidenceRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("late.png"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain(Ended));
        }

        [Test]
        public async Task Should_Answer409AndKeepTheFile_When_TheAuthorDeletesFromAClosedRun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var attached = await Api.Runs(Engineer)
                .AttachEvidenceAsync(People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("mine.png"), Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            var refused = await Api.Runs(Engineer)
                .DeleteEvidenceRawAsync(People.Banking, sheet.Run, sheet.ExecA, attached.Id, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(
                    ApiClient.Deserialize<Problem>(refused).Detail,
                    Does.Contain(Ended).And.Not.Contain("only remove evidence you attached"));
                Assert.That(execution.Evidence, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_Answer403_When_AReaderRecordsInAClosedRun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            var refused = await Api.Runs(Reader).RecordRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed), "0", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the permission is asked first: " + refused.Content);
        }

        [Test]
        public async Task Should_TakeTheResultAgain_When_AClosedRunIsReopened()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var body = ResultBodies.Verdict(sheet.Passed);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);
            var closed = await Api.Runs(Lead).RecordRawAsync(People.Banking, sheet.Run, sheet.ExecA, body, "0", Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("IN_PROGRESS"), HttpStatusCode.OK, Cancellation);

            var reopened = await Api.Runs(Lead).RecordRawAsync(People.Banking, sheet.Run, sheet.ExecA, body, "0", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(closed.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), closed.Content);
                Assert.That(reopened.StatusCode, Is.EqualTo(HttpStatusCode.OK), reopened.Content);
            });
        }

        [Test]
        public async Task Should_StillServeReads_When_TheRunIsClosed()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            var execution = await Api.Runs(Reader).ExecutionRawAsync(People.Banking, sheet.Run, sheet.ExecA, Cancellation);
            var run = await Api.Runs(Reader).GetAsync(People.Banking, sheet.Run, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(execution.StatusCode, Is.EqualTo(HttpStatusCode.OK), execution.Content);
                Assert.That(run.Status, Is.EqualTo(TestRunStatus.COMPLETED));
            });
        }
    }

    /// <summary><c>PUT …/assignee</c> — one row of the checklist, given and taken back.</summary>
    public sealed class Assignment : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_ServeTheAssigneeOnTheReadToo_When_AnEngineerAssigns()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var assigned = await Api.Runs(Engineer).AssignAsync(
                People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.Lead), HttpStatusCode.OK, Cancellation);

            var read = await Api.Runs(Reader).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(assigned.Assignee?.Id, Is.EqualTo(People.Lead));
                Assert.That(read.Assignee?.DisplayName, Is.EqualTo("L. Lead of Acme"));
            });
        }

        [Test]
        public async Task Should_Unassign_When_TheAssigneeIsNull()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Engineer).AssignAsync(
                People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.Lead), HttpStatusCode.OK, Cancellation);

            var cleared = await Api.Runs(Engineer)
                .AssignRawAsync(People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(null), Cancellation);

            Assert.That(cleared.StatusCode, Is.EqualTo(HttpStatusCode.OK), cleared.Content);
            Assert.That(new ServedJson(ApiClient.Body(cleared)).NullNames(), Does.Contain("assignee"));
        }

        [Test]
        public async Task Should_LeaveTheVerdictItsAuthorAndItsTime_When_AssigningARecordedRow()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Engineer).RecordAsync(
                People.Banking, sheet.Run, sheet.ExecA, ResultBodies.Verdict(sheet.Passed, "Worked"), "0", HttpStatusCode.OK, Cancellation);
            var before = await Api.Runs(Reader).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);

            await Api.Runs(Lead).AssignAsync(
                People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.Lead), HttpStatusCode.OK, Cancellation);

            var after = await Api.Runs(Reader).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(after.Status?.Id, Is.EqualTo(sheet.Passed));
                Assert.That(after.ExecutedBy?.Id, Is.EqualTo(People.Engineer));
                Assert.That(after.ExecutedAt, Is.EqualTo(before.ExecutedAt));
            });
        }

        [Test]
        public async Task Should_Answer403_When_AReaderAssigns()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Reader)
                .AssignRawAsync(People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.Lead), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        }

        [Test]
        public async Task Should_Answer403_When_AnAutomationServiceAssigns()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Robot)
                .AssignRawAsync(People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.Lead), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        }

        [Test]
        public async Task Should_Answer400OnAssigneeId_When_TheUserIsAnotherCompanys()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Engineer)
                .AssignRawAsync(People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.Outsider), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("assigneeId"));
            var read = await Api.Runs(Reader).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.That(read.Assignee, Is.Null);
        }

        [Test]
        public async Task Should_Answer200_When_TheAssigneeIsAMemberWithNoGrant()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var assigned = await Api.Runs(Engineer)
                .AssignRawAsync(People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.NoGrant), Cancellation);

            Assert.That(assigned.StatusCode, Is.EqualTo(HttpStatusCode.OK), assigned.Content);
        }

        [Test]
        public async Task Should_Answer409NamingReopen_When_TheRunIsClosed()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            await Api.Runs(Lead)
                .SetStatusAsync(People.Banking, sheet.Run, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

            var refused = await Api.Runs(Engineer)
                .AssignRawAsync(People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.Lead), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            Assert.That(
                ApiClient.Deserialize<Problem>(refused).Detail,
                Does.Contain("checklist can no longer be reorganised").And.Contain("Reopen the run"));
        }

        [Test]
        public async Task Should_WriteOneAuditRow_When_TheSamePersonIsAssignedTwice()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            var body = RunBodies.Assignee(People.Lead);

            await Api.Runs(Engineer).AssignAsync(People.Banking, sheet.Run, sheet.ExecA, body, HttpStatusCode.OK, Cancellation);
            await Api.Runs(Engineer).AssignAsync(People.Banking, sheet.Run, sheet.ExecA, body, HttpStatusCode.OK, Cancellation);

            var audit = await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation);
            Assert.That(audit.Count(entry => entry.Action == "execution.assigned"), Is.EqualTo(1));
        }

        [Test]
        public async Task Should_NameBothEndsInTheAuditRow_When_APersonIsTakenOff()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var mark = await PlanRows.AuditMarkAsync(People.Acme, Cancellation);
            await Api.Runs(Engineer).AssignAsync(
                People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(People.Lead), HttpStatusCode.OK, Cancellation);

            await Api.Runs(Engineer).AssignAsync(
                People.Banking, sheet.Run, sheet.ExecA, RunBodies.Assignee(null), HttpStatusCode.OK, Cancellation);

            var audit = (await PlanRows.AuditSinceAsync(People.Acme, mark, Cancellation))
                .Single(entry => entry.Action == "execution.unassigned");
            Assert.Multiple(() =>
            {
                Assert.That(audit.ChangeString("from"), Is.EqualTo(People.Lead.ToString("D")));
                Assert.That(audit.Change("to"), Is.EqualTo("null"));
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheExecutionIsUnreachableThoughTheCallerMayWrite()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Lead)
                .AssignRawAsync(People.Banking, sheet.Run, sheet.ExecOld, RunBodies.Assignee(People.Lead), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }

        [Test]
        public async Task Should_Answer401_When_AnAssignmentCarriesNoToken()
        {
            var refused = await Api.Runs(string.Empty)
                .AssignRawAsync(People.Banking, Ids.NewId(), Ids.NewId(), RunBodies.Assignee(null), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}
