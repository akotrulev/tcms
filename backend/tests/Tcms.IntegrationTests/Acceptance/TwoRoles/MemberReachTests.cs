using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// AC1 and AC2 of <c>docs/specs/2026-12-12-two-project-roles-design.md</c>: a Member does the project's work and nothing a
/// Manager holds. One or more endpoints per module; the rows are TP-013–TP-017, TP-019, TP-021 and TP-022 of
/// <c>docs/test-plans/034-two-project-roles.md</c>.
/// </summary>
[TestFixture]
public sealed class MemberReachTests : TwoRolesTest
{
    [Test, Category("AC1"), Category("TP-013"), Category("TC-ROLE-016")]
    public async Task Should_CreateEditAndDeleteACase_When_TheCallerIsAMember()
    {
        var suite = await Content.SuiteAsync();
        var cases = Api.Cases(World.Milo.Session);
        var created = await cases.CreateJsonAsync(
            World.Alpha, CaseBody.NewCase("Tmp case", suite), null, HttpStatusCode.Created, Cancellation);

        var edited = await cases.UpdateJsonAsync(
            World.Alpha, created.Id, CaseBody.Delta("Tmp case, edited"), null, HttpStatusCode.OK, Cancellation);
        await cases.DeleteAsync(World.Alpha, created.Id, HttpStatusCode.NoContent, Cancellation);
        var gone = await cases.GetRawAsync(World.Alpha, created.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edited.Title, Is.EqualTo("Tmp case, edited"));
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), gone.Content);
        });
    }

    [Test, Category("AC1"), Category("TP-013"), Category("TC-ROLE-016")]
    public async Task Should_CreateEditAndDeleteASuite_When_TheCallerIsAMember()
    {
        var suites = Api.Suites(World.Milo.Session);
        var created = await suites.CreateAsync(
            World.Alpha, new SuiteInput(null, null, "Refunds", null, null, null), null, HttpStatusCode.Created, Cancellation);

        var edited = await suites.UpdateAsync(
            World.Alpha, created.Id, new SuiteInput(null, null, "Refunds, edited", null, null, null), null, HttpStatusCode.OK,
            Cancellation);
        await suites.DeleteAsync(World.Alpha, created.Id, HttpStatusCode.NoContent, Cancellation);
        var listed = await suites.ListAsync(World.Alpha, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edited.Name, Is.EqualTo("Refunds, edited"));
            Assert.That(listed.Select(suite => suite.Id), Does.Not.Contain(created.Id));
        });
    }

    [Test, Category("AC1"), Category("TP-013"), Category("TC-ROLE-017")]
    public async Task Should_CreateRenameAndDeleteAPlan_When_TheCallerIsAMember()
    {
        var plans = Api.Plans(World.Milo.Session);
        var created = await plans.CreateAsync(
            World.Alpha, new PlanDraftDto { Name = "Tmp plan" }, HttpStatusCode.Created, Cancellation);

        var renamed = await plans.RenameAsync(
            World.Alpha, created.Id, new PlanRenameDto { Name = "Tmp plan, edited" }, HttpStatusCode.OK, Cancellation);
        var deleted = await plans.DeleteRawAsync(World.Alpha, created.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(renamed.Name, Is.EqualTo("Tmp plan, edited"));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        });
    }

    [Test, Category("AC1"), Category("TP-013"), Category("TC-ROLE-017")]
    public async Task Should_StartAmendAndCloseARunWithEvidence_When_TheCallerIsAMember()
    {
        var testCase = await Content.CaseAsync(await Content.SuiteAsync());
        var statuses = await Api.Projects(World.Milo.Session).StatusesAsync(World.Alpha, Cancellation);
        var runs = Api.Runs(World.Milo.Session);
        var run = await runs.CreateAsync(
            World.Alpha, RunBodies.OnCases("Member run", testCase.Id), null, HttpStatusCode.Created, Cancellation);
        var execution = (await runs.GetAsync(World.Alpha, run.Id, HttpStatusCode.OK, Cancellation)).Executions.Single();

        await runs.RecordAsync(
            World.Alpha, run.Id, execution.Id, ResultBodies.Verdict(statuses.Single(status => status.Name == "Passed").Id),
            null, HttpStatusCode.OK, Cancellation);
        var amended = await runs.RecordAsync(
            World.Alpha, run.Id, execution.Id, ResultBodies.Verdict(statuses.Single(status => status.Name == "Failed").Id),
            null, HttpStatusCode.OK, Cancellation);
        var evidence = await runs.AttachEvidenceAsync(
            World.Alpha, run.Id, execution.Id, EvidenceUpload.Image("refund.png"), Cancellation);
        var removed = await runs.DeleteEvidenceRawAsync(World.Alpha, run.Id, execution.Id, evidence.Id, Cancellation);
        var closed = await runs.SetStatusAsync(
            World.Alpha, run.Id, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(amended.Status?.Name, Is.EqualTo("Failed"));
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(closed.Status, Is.EqualTo(TestRunStatus.COMPLETED));
        });
    }

    [Test, Category("AC1"), Category("TP-014"), Category("TC-ROLE-018")]
    public async Task Should_PublishADocumentAndDeleteAnArtifact_When_TheCallerIsAMember()
    {
        var page = await Content.DraftPageAsync();
        var artifact = await Content.ArtifactAsync();

        var published = await Api.DocPages(World.Milo.Session).SetStatusAsync(World.Alpha, page, "PUBLISHED", Cancellation);
        var renamed = await Api.Artifacts(World.Milo.Session).EditRawAsync(
            World.Alpha, artifact, ArtifactBodies.Edit("Audit evidence 2026", "Compliance", null), Cancellation);
        var deleted = await Api.Artifacts(World.Milo.Session).DeleteRawAsync(World.Alpha, artifact, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(published.Status.ToString(), Is.EqualTo("PUBLISHED"));
            Assert.That(renamed.StatusCode, Is.EqualTo(HttpStatusCode.OK), renamed.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        });
    }

    [Test, Category("AC1"), Category("TP-014"), Category("TC-ROLE-018")]
    public async Task Should_ReadAndExportAReport_When_TheCallerIsAMember()
    {
        var run = await Seed.RunAsync(World.Company, World.Alpha, new RunRow("RUN-501", 501), Cancellation);
        var reports = Api.Reports(World.Milo.Session);

        var capabilities = await reports.CapabilitiesRawAsync(World.Alpha, Cancellation);
        var exported = await reports.GenerateRawAsync(
            World.Alpha, ReportBodies.Generate("run_summary", "MD", run), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(capabilities.StatusCode, Is.EqualTo(HttpStatusCode.OK), capabilities.Content);
            Assert.That(exported.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), exported.Content);
        });
    }

    [Test, Category("AC1"), Category("TP-015"), Category("TC-ROLE-019")]
    public async Task Should_RankTheBacklogAndDeleteAnIssue_When_TheCallerIsAMember()
    {
        var first = await Content.IssueAsync(501, "First in the backlog");
        var second = await Content.IssueAsync(502, "Second in the backlog");
        var issues = Api.Issues(World.Milo.Session);

        var ranked = await issues.RankBeforeRawAsync(second, first, Cancellation);
        var deleted = await issues.DeleteRawAsync(first, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ranked.StatusCode, Is.EqualTo(HttpStatusCode.OK), ranked.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        });
    }

    [Test, Category("AC1"), Category("TP-015"), Category("TC-ROLE-019")]
    public async Task Should_EditAReleaseAndLeaveItUnpublished_When_TheCallerIsAMember()
    {
        var release = await Content.ReleaseAsync();

        var edited = await Api.Releases(World.Milo.Session).UpdateRawAsync(
            release, new CaseBody().With("description", "Autumn release"), Cancellation);
        var read = await Api.Releases(World.Milo.Session).GetAsync(release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.OK), edited.Content);
            Assert.That(read.Description, Is.EqualTo("Autumn release"));
            Assert.That(read.ReleasedAt, Is.Null);
        });
    }

    [Test, Category("AC1"), Category("TP-016"), Category("TC-ROLE-020")]
    public async Task Should_LogAndReadTheirOwnTime_When_TheCallerIsAMember()
    {
        var issue = await Content.TimedIssueAsync(501);
        var timesheets = Api.Timesheets(World.Milo.Session);

        var entry = await timesheets.LogAsync(TimeEntryBodies.Issue(issue, DateOnly.FromDateTime(TargetNow.UtcDateTime), 2), Cancellation);
        var period = await timesheets.GetAsync(entry.PeriodId, Cancellation);

        Assert.That(period.Entries.Select(logged => logged.Hours), Is.EqualTo(new[] { 2d }));
    }

    [Test, Category("AC1"), Category("AC16"), Category("TP-017"), Category("TC-ROLE-021")]
    public async Task Should_ApproveACase_When_AMemberDidNotSubmitIt()
    {
        await Content.ReviewOnAsync(authorMayApproveOwnWork: false);
        var testCase = await Content.SubmittedCaseAsync(World.Mara);

        var approved = await Api.Cases(World.Milo.Session).SetStatusRawAsync(
            World.Alpha, testCase, BulkBodies.Status("APPROVED"), Cancellation);

        Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.OK), approved.Content);
    }

    [Test, Category("AC1"), Category("AC16"), Category("TP-017"), Category("TC-ROLE-021")]
    public async Task Should_ApproveASuite_When_AMemberDidNotSubmitIt()
    {
        await Content.ReviewOnAsync(authorMayApproveOwnWork: false);
        var suite = await Content.SubmittedSuiteAsync(World.Mara);

        var approved = await Api.Suites(World.Milo.Session).SetStatusRawAsync(World.Alpha, suite, "APPROVED", Cancellation);

        Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.OK), approved.Content);
    }

    [Test, Category("AC1"), Category("AC16"), Category("TP-017"), Category("TC-ROLE-021")]
    public async Task Should_ApproveAPlan_When_AMemberDidNotSubmitIt()
    {
        await Content.ReviewOnAsync(authorMayApproveOwnWork: false);
        var plan = await Content.SubmittedPlanAsync(World.Mara);

        var approved = await Api.Plans(World.Milo.Session).SetStatusRawAsync(
            World.Alpha, plan, new PlanStatusInput(PlanStatusInputStatus.APPROVED), Cancellation);

        Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.OK), approved.Content);
    }

    [Test, Category("AC2"), Category("TP-019"), Category("TC-ROLE-022")]
    public async Task Should_Answer403AndKeepTheBoards_When_AMemberChangesSettingsBoardColumnsOrWorkflow()
    {
        var statuses = await TrackerRows.StatusesAsync(World.Company, World.Alpha, Cancellation);
        var column = BoardInputs.Column("Everything else", statuses, null, "New");
        var workflow = await Api.Workflows(World.Mara.Session).GetAsync(World.Alpha, Cancellation);
        var boardsBefore = await Api.Boards(World.Mara.Session).ListAsync(World.Alpha, Cancellation);

        var settings = await Api.Projects(World.Milo.Session).SaveSettingsRawAsync(
            World.Alpha, SettingsBodies.OnePeerReview(), Cancellation);
        var board = await Api.Boards(World.Milo.Session).CreateRawAsync(
            World.Alpha, new BoardInput([column], "Milo's board", SwimlaneBy.NONE), Cancellation);
        var moved = await Api.Workflows(World.Milo.Session).PutRawAsync(World.Alpha, workflow.WithFirstStatusLast(), Cancellation);

        var boardsAfter = await Api.Boards(World.Mara.Session).ListAsync(World.Alpha, Cancellation);
        var settingsAfter = await Api.Projects(World.Mara.Session).SettingsAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(settings.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), settings.Content);
            Assert.That(board.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), board.Content);
            Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), moved.Content);
            Assert.That(boardsAfter.Select(listed => listed.Name), Is.EqualTo(boardsBefore.Select(listed => listed.Name)));
            Assert.That(settingsAfter.RequiredPeerReviews, Is.Zero);
        });
    }

    [Test, Category("AC2"), Category("TP-021"), Category("TC-ROLE-024")]
    public async Task Should_Answer403_When_AMemberPublishesAReleaseOrReadsTheAuditTrail()
    {
        var release = await Content.ReleaseAsync();

        var publish = await Api.Releases(World.Milo.Session).PublishRawAsync(release, Cancellation);
        var audit = await Api.AuditEvents(World.Milo.Session).ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation);
        var read = await Api.Releases(World.Mara.Session).GetAsync(release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(publish.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), publish.Content);
            Assert.That(audit.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), audit.Content);
            Assert.That(read.ReleasedAt, Is.Null);
        });
    }

    [Test, Category("AC2"), Category("TP-022"), Category("TC-ROLE-025")]
    public async Task Should_Answer403_When_AMemberReadsOrApprovesOthersTimeOrStaffsTheProject()
    {
        var issue = await Content.TimedIssueAsync(501);
        var day = DateOnly.FromDateTime(TargetNow.UtcDateTime);
        var maraSheets = Api.Timesheets(World.Mara.Session);
        var entry = await maraSheets.LogAsync(TimeEntryBodies.Issue(issue, day, 1), Cancellation);
        await maraSheets.SubmitAsync(entry.PeriodId, Cancellation);
        var milo = World.Milo.Session;

        var read = await Api.Timesheets(milo).GetRawAsync(entry.PeriodId, Cancellation);
        var edit = await Api.Timesheets(milo).AmendRawAsync(entry.Id, TimeEntryBodies.Issue(issue, day, 8), Cancellation);
        var approve = await Api.Timesheets(milo).DecideRawAsync(
            entry.PeriodId, new TimesheetDecisionInput(TimesheetDecisionInputDecision.APPROVE, null), Cancellation);
        var staffing = await Api.Allocations(milo).StaffingRawAsync(World.Alpha, day, day.AddDays(7), Cancellation);
        var allocate = await Api.Allocations(milo).CreateRawAsync(
            World.Alpha,
            new AllocationInput(CalendarDay.Of(day.AddDays(7)), null, 50, World.Nina.Id, CalendarDay.Of(day)),
            Cancellation);

        var after = await maraSheets.GetAsync(entry.PeriodId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), read.Content);
            Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), edit.Content);
            Assert.That(approve.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), approve.Content);
            Assert.That(staffing.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), staffing.Content);
            Assert.That(allocate.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), allocate.Content);
            Assert.That(after.Entries.Select(logged => logged.Hours), Is.EqualTo(new[] { 1d }));
            Assert.That(after.State.ToString(), Is.EqualTo("SUBMITTED"));
        });
    }

    [Test, Category("AC1"), Category("TP-013"), Category("TC-ROLE-014")]
    public async Task Should_TakeACaseToAClosedRunWithADefectAndTime_When_TheCallerIsAMember()
    {
        var timed = await Content.TimedIssueAsync(503);
        var statuses = await Api.Projects(World.Milo.Session).StatusesAsync(World.Alpha, Cancellation);
        var suite = await Api.Suites(World.Milo.Session).CreateAsync(
            World.Alpha, new SuiteInput(null, null, "Refunds", null, null, null), null, HttpStatusCode.Created, Cancellation);
        var testCase = await Api.Cases(World.Milo.Session).CreateJsonAsync(
            World.Alpha, CaseBody.NewCase("Refund is paid once", suite.Id), null, HttpStatusCode.Created, Cancellation);
        var plan = await Api.Plans(World.Milo.Session).CreateAsync(
            World.Alpha, new PlanDraftDto { Name = "Refund release", CaseIds = [testCase.Id] }, HttpStatusCode.Created,
            Cancellation);
        var runs = Api.Runs(World.Milo.Session);
        var run = await runs.CreateAsync(
            World.Alpha, RunBodies.FromPlan("Refund run", plan.Id), null, HttpStatusCode.Created, Cancellation);
        var row = (await runs.GetAsync(World.Alpha, run.Id, HttpStatusCode.OK, Cancellation)).Executions.Single();

        await runs.RecordAsync(
            World.Alpha, run.Id, row.Id, ResultBodies.Verdict(statuses.Single(status => status.Name == "Failed").Id),
            null, HttpStatusCode.OK, Cancellation);
        var evidence = await runs.AttachEvidenceAsync(
            World.Alpha, run.Id, row.Id, EvidenceUpload.Image("refund.png"), Cancellation);
        var issues = Api.Issues(World.Milo.Session);
        var issue = await issues.CreateAsync(
            IssueBodies.New(World.Alpha, await issues.TypeIdAsync(World.Alpha, "Task", Cancellation), "Refund is paid twice"),
            Cancellation);
        await issues.CommentAsync(issue.Key, "Seen in the refund run", Cancellation);
        await runs.LinkDefectAsync(
            World.Alpha, run.Id, row.Id, DefectBodies.Link(issue.Key, $"https://tracker.acme.test/{issue.Key}"),
            HttpStatusCode.Created, Cancellation);
        var closed = await runs.SetStatusAsync(
            World.Alpha, run.Id, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);
        var report = await Api.Reports(World.Milo.Session).GenerateRawAsync(
            World.Alpha, ReportBodies.Generate("run_summary", "MD", run.Id), null, Cancellation);
        var time = await Api.Timesheets(World.Milo.Session).LogAsync(
            TimeEntryBodies.Issue(timed, DateOnly.FromDateTime(TargetNow.UtcDateTime), 1), Cancellation);

        var recorded = await runs.ExecutionAsync(World.Alpha, run.Id, row.Id, HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(closed.Status, Is.EqualTo(TestRunStatus.COMPLETED));
            Assert.That(recorded.Status?.Name, Is.EqualTo("Failed"));
            Assert.That(recorded.Evidence.Select(attached => attached.Id), Is.EqualTo(new[] { evidence.Id }));
            Assert.That(recorded.Defects.Select(defect => defect.ExternalKey), Is.EqualTo(new[] { issue.Key }));
            Assert.That(report.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), report.Content);
            Assert.That(time.PeriodId, Is.Not.EqualTo(Guid.Empty));
        });
    }
}
