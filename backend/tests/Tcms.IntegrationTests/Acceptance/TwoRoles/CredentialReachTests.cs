using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// AC11, AC12 and AC13 of <c>docs/specs/2026-12-12-two-project-roles-design.md</c>: what an assistant and a CI credential may
/// do (TP-008, TP-009, TP-032–TP-035, TP-044, TP-055's credential fields). The AC11 and AC12 tests take their credentials
/// from <c>/me/assistants</c> or the database, never from the CI-credential endpoints.
/// </summary>
[TestFixture]
public sealed class CredentialReachTests : TwoRolesTest
{
    private static readonly TestCaseData[] RefusedCredentials =
    [
        new TestCaseData("", null, "name").SetArgDisplayNames("an empty name"),
        new TestCaseData(new string('n', 101), null, "name").SetArgDisplayNames("a 101 character name"),
        new TestCaseData("late-ci", -1, "expiresAt").SetArgDisplayNames("an expiry yesterday"),
    ];

    private static readonly TestCaseData[] NameBoundaries =
    [
        new TestCaseData(new string('n', 1)).SetArgDisplayNames("1 character"),
        new TestCaseData(new string('n', 100)).SetArgDisplayNames("100 characters"),
    ];

    [Test, Category("AC11"), Category("TP-009"), Category("TC-ROLE-050")]
    public async Task Should_DoMemberWork_When_TheCallerIsAManagersAssistant()
    {
        await Content.ReviewOnAsync(authorMayApproveOwnWork: false);
        var submitted = await Content.SubmittedCaseAsync(World.Milo);
        var issue = await Content.TimedIssueAsync(501);
        var doomed = await Content.IssueAsync(502, "Delete me");
        var bot = (await Api.Assistants(World.Mara.Session).ConnectAsync(
            new AssistantInput("mara-bot", null), HttpStatusCode.Created, Cancellation)).Secret;

        var approved = await Api.Cases(bot).SetStatusRawAsync(World.Alpha, submitted, BulkBodies.Status("APPROVED"), Cancellation);
        var edited = await Api.Cases(bot).UpdateJsonRawAsync(
            World.Alpha, submitted, CaseBody.Delta("Edited by the assistant"), null, Cancellation);
        var deleted = await Api.Issues(bot).DeleteRawAsync(doomed, Cancellation);
        var logged = await Api.Timesheets(bot).LogRawAsync(
            TimeEntryBodies.Issue(issue, DateOnly.FromDateTime(TargetNow.UtcDateTime), 1), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.OK), approved.Content);
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.OK), edited.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
            Assert.That(logged.StatusCode, Is.EqualTo(HttpStatusCode.Created), logged.Content);
        });
    }

    [Test, Category("AC11"), Category("TP-009"), Category("TC-ROLE-013")]
    public async Task Should_Answer403ForManagerWork_When_TheCallerIsAManagersAssistant()
    {
        var release = await Content.ReleaseAsync();
        var issue = await Content.TimedIssueAsync(501);
        var sheets = Api.Timesheets(World.Milo.Session);
        var entry = await sheets.LogAsync(
            TimeEntryBodies.Issue(issue, DateOnly.FromDateTime(TargetNow.UtcDateTime), 1), Cancellation);
        await sheets.SubmitAsync(entry.PeriodId, Cancellation);
        var statuses = await TrackerRows.StatusesAsync(World.Company, World.Alpha, Cancellation);
        var column = BoardInputs.Column("Everything else", statuses, null, "New");
        var bot = (await Api.Assistants(World.Mara.Session).ConnectAsync(
            new AssistantInput("mara-bot", null), HttpStatusCode.Created, Cancellation)).Secret;

        var settings = await Api.Projects(bot).SaveSettingsRawAsync(
            World.Alpha, SettingsBodies.OnePeerReview(), Cancellation);
        var board = await Api.Boards(bot).CreateRawAsync(
            World.Alpha, new BoardInput([column], "Bot board", SwimlaneBy.NONE), Cancellation);
        var add = await Api.RoleAssignments(bot).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id), Cancellation);
        var publish = await Api.Releases(bot).PublishRawAsync(release, Cancellation);
        var audit = await Api.AuditEvents(bot).ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation);
        var approve = await Api.Timesheets(bot).DecideRawAsync(
            entry.PeriodId, new TimesheetDecisionInput(TimesheetDecisionInputDecision.APPROVE, null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(settings.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), settings.Content);
            Assert.That(board.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), board.Content);
            Assert.That(add.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), add.Content);
            Assert.That(publish.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), publish.Content);
            Assert.That(audit.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), audit.Content);
            Assert.That(approve.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), approve.Content);
        });
    }

    [Test, Category("AC11"), Category("TP-009"), Category("TC-ROLE-013")]
    public async Task Should_LoseTheProjectOnTheNextRequest_When_TheAssistantsOwnerIsRemovedFromIt()
    {
        var testCase = await Content.CaseAsync(await Content.SuiteAsync());
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Nina.Id, World.Alpha, Cancellation);
        var bot = (await Api.Assistants(World.Mara.Session).ConnectAsync(
            new AssistantInput("mara-bot", null), HttpStatusCode.Created, Cancellation)).Secret;

        var before = await Api.Cases(bot).GetRawAsync(World.Alpha, testCase.Id, Cancellation);
        var beta = await Api.Projects(bot).GetRawAsync(World.Beta, Cancellation);
        var removed = await Api.RoleAssignments(World.Nina.Session).RevokeRawAsync(World.MaraGrant, Cancellation);
        var after = await Api.Cases(bot).GetRawAsync(World.Alpha, testCase.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
            Assert.That(beta.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), beta.Content);
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), after.Content);
        });
    }

    [Test, Category("AC12"), Category("TP-032"), Category("TC-ROLE-043")]
    public async Task Should_ReadCasesIssuesAndTheBoardOfItsProjectOnly_When_TheCallerIsACiCredential()
    {
        var testCase = await Content.CaseAsync(await Content.SuiteAsync());
        var issue = await Content.IssueAsync(501, "Checkout total is wrong");
        var token = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", token, Cancellation);
        var ci = token.Secret;

        var readCase = await Api.Cases(ci).GetRawAsync(World.Alpha, testCase.Id, Cancellation);
        var readIssue = await Api.Issues(ci).GetRawAsync(issue, Cancellation);
        var boards = await Api.Boards(ci).ListRawAsync(World.Alpha, Cancellation);
        var beta = await Api.Boards(ci).ListRawAsync(World.Beta, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(readCase.StatusCode, Is.EqualTo(HttpStatusCode.OK), readCase.Content);
            Assert.That(readIssue.StatusCode, Is.EqualTo(HttpStatusCode.OK), readIssue.Content);
            Assert.That(boards.StatusCode, Is.EqualTo(HttpStatusCode.OK), boards.Content);
            Assert.That(beta.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), beta.Content);
        });
    }

    [Test, Category("AC12"), Category("TP-032"), Category("TC-ROLE-044")]
    public async Task Should_StartARunAndPostResultsAndEvidence_When_TheCallerIsACiCredential()
    {
        var testCase = await Content.CaseAsync(await Content.SuiteAsync());
        var token = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", token, Cancellation);
        var runs = Api.Runs(token.Secret);

        var run = await runs.CreateAsync(
            World.Alpha, RunBodies.OnCases("Pipeline run", testCase.Id), null, HttpStatusCode.Created, Cancellation);
        var report = await Api.Ingestions(token.Secret).IngestRawAsync(
            World.Alpha,
            IngestionBodies.Junit(JUnitReportBuilder.Report(JUnitReportBuilder.Case("checkout", "total", "off by one"))),
            "build-4412",
            Cancellation);
        var execution = (await runs.GetAsync(World.Alpha, run.Id, HttpStatusCode.OK, Cancellation)).Executions.Single();
        var evidence = await runs.AttachEvidenceRawAsync(
            World.Alpha, run.Id, execution.Id, EvidenceUpload.Text("build.log", "total differs"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(report.StatusCode, Is.EqualTo(HttpStatusCode.Created), report.Content);
            Assert.That(evidence.StatusCode, Is.EqualTo(HttpStatusCode.Created), evidence.Content);
        });
    }

    [Test, Category("AC12"), Category("TP-032"), Category("TC-ROLE-045")]
    public async Task Should_CreateEditMoveAndCommentOnAnIssue_When_TheCallerIsACiCredential()
    {
        var token = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", token, Cancellation);
        var issues = Api.Issues(token.Secret);
        var type = await issues.TypeIdAsync(World.Alpha, "Task", Cancellation);
        var created = await issues.CreateAsync(IssueBodies.New(World.Alpha, type, "Checkout total is wrong"), Cancellation);

        var edited = await issues.UpdateRawAsync(created.Key, new CaseBody().With("title", "Checkout total is off"), Cancellation);
        var moved = await issues.TransitionRawAsync(created.Key, created.AllowedTransitions.First().Id, Cancellation);
        var commented = await issues.CommentRawAsync(created.Key, "Seen again in build 4412", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.OK), edited.Content);
            Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.OK), moved.Content);
            Assert.That(commented.StatusCode, Is.EqualTo(HttpStatusCode.Created), commented.Content);
        });
    }

    [Test, Category("AC12"), Category("TP-033"), Category("TC-ROLE-048")]
    public async Task Should_Answer403AndChangeNothing_When_ACiCredentialAsksForWorkItsKeysDoNotCover()
    {
        var testCase = await Content.CaseAsync(await Content.SuiteAsync());
        var issue = await Content.IssueAsync(501, "Checkout total is wrong");
        var timed = await Content.TimedIssueAsync(503);
        var run = await Seed.RunAsync(World.Company, World.Alpha, new RunRow("RUN-501", 501), Cancellation);
        var token = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", token, Cancellation);
        var ci = token.Secret;

        var deleteIssue = await Api.Issues(ci).DeleteRawAsync(issue, Cancellation);
        var editCase = await Api.Cases(ci).UpdateJsonRawAsync(
            World.Alpha, testCase.Id, CaseBody.Delta("Edited by the pipeline"), null, Cancellation);
        var deleteCase = await Api.Cases(ci).DeleteRawAsync(World.Alpha, testCase.Id, Cancellation);
        var report = await Api.Reports(ci).CapabilitiesRawAsync(World.Alpha, Cancellation);
        var close = await Api.Runs(ci).SetStatusRawAsync(World.Alpha, run, RunBodies.Status("COMPLETED"), Cancellation);
        var time = await Api.Timesheets(ci).LogRawAsync(
            TimeEntryBodies.Issue(timed, DateOnly.FromDateTime(TargetNow.UtcDateTime), 1), Cancellation);

        var caseAfter = await Api.Cases(World.Mara.Session).GetAsync(World.Alpha, testCase.Id, HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(deleteIssue.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), deleteIssue.Content);
            Assert.That(editCase.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), editCase.Content);
            Assert.That(deleteCase.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), deleteCase.Content);
            Assert.That(report.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), report.Content);
            Assert.That(close.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), close.Content);
            Assert.That(time.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), time.Content);
            Assert.That(caseAfter.Title, Is.EqualTo(testCase.Title));
        });
    }

    [Test, Category("AC12"), Category("TP-033"), Category("TC-ROLE-049")]
    public async Task Should_Answer403ForEveryManagerAction_When_TheCallerIsACiCredential()
    {
        var release = await Content.ReleaseAsync();
        var statuses = await TrackerRows.StatusesAsync(World.Company, World.Alpha, Cancellation);
        var column = BoardInputs.Column("Everything else", statuses, null, "New");
        var token = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", token, Cancellation);
        var ci = token.Secret;

        var settings = await Api.Projects(ci).SaveSettingsRawAsync(
            World.Alpha, SettingsBodies.OnePeerReview(), Cancellation);
        var board = await Api.Boards(ci).CreateRawAsync(
            World.Alpha, new BoardInput([column], "Pipeline board", SwimlaneBy.NONE), Cancellation);
        var add = await Api.RoleAssignments(ci).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id), Cancellation);
        var publish = await Api.Releases(ci).PublishRawAsync(release, Cancellation);
        var audit = await Api.AuditEvents(ci).ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(settings.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), settings.Content);
            Assert.That(board.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), board.Content);
            Assert.That(add.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), add.Content);
            Assert.That(publish.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), publish.Content);
            Assert.That(audit.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), audit.Content);
        });
    }

    [Test, Category("AC13"), Category("TP-008"), Category("TC-ROLE-008")]
    public async Task Should_KeepAnIssueForAFailureAndStop_When_AManagersCiCredentialIsRevoked()
    {
        var credentials = Api.CiCredentials(World.Mara.Session);
        var created = await credentials.CreateAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "alpha-ci"), HttpStatusCode.Created, Cancellation);
        var failing = IngestionBodies.Junit(JUnitReportBuilder.Report(JUnitReportBuilder.Case("checkout", "total", "off by one")));
        var issues = Api.Issues(created.Secret);

        await Api.Ingestions(created.Secret).IngestAsync(World.Alpha, failing, "build-4412", HttpStatusCode.Created, Cancellation);
        var issue = await issues.CreateAsync(
            IssueBodies.New(World.Alpha, await issues.TypeIdAsync(World.Alpha, "Task", Cancellation), "checkout.total fails"),
            Cancellation);
        var commented = await issues.CommentRawAsync(issue.Key, "Fails in build 4412", Cancellation);
        var edited = await issues.UpdateRawAsync(issue.Key, new CaseBody().With("title", "checkout.total is off"), Cancellation);
        var deleted = await issues.DeleteRawAsync(issue.Key, Cancellation);
        var revoked = await credentials.RevokeRawAsync(World.Alpha, created.Id, Cancellation);
        var afterwards = await Api.Ingestions(created.Secret).IngestRawAsync(World.Alpha, failing, "build-4413", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(commented.StatusCode, Is.EqualTo(HttpStatusCode.Created), commented.Content);
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.OK), edited.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), deleted.Content);
            Assert.That(revoked.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), revoked.Content);
            Assert.That(afterwards.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), afterwards.Content);
        });
    }

    [Test, Category("AC13"), Category("TP-034"), Category("TC-ROLE-059")]
    public async Task Should_ShowTheSecretOnceAndListNewestFirst_When_AManagerCreatesCiCredentials()
    {
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Ada.Id, RoleIds.Agent, World.Alpha, "an-assistant", SecretMint.ApiToken(), Cancellation);
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Bruno.Id, RoleIds.AutomationService, World.Beta, "beta-ci", SecretMint.ApiToken(), Cancellation);
        var credentials = Api.CiCredentials(World.Mara.Session);
        var first = await credentials.CreateAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "first"), HttpStatusCode.Created, Cancellation);
        var second = await credentials.CreateAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "second"), HttpStatusCode.Created, Cancellation);

        var listed = await credentials.ListRawAsync(World.Alpha, Cancellation);
        var trail = await Api.AuditEvents(World.Mara.Session).ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation);

        var rows = ApiClient.Deserialize<List<Tcms.Http.Contract.CiCredential>>(listed);
        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Id), Is.EqualTo(new[] { second.Id, first.Id }));
            Assert.That(rows.Select(row => row.OwnerId), Is.All.EqualTo(World.Mara.Id));
            Assert.That(listed.Content, Does.Not.Contain(first.Secret).And.Not.Contain(second.Secret));
            Assert.That(trail.StatusCode, Is.EqualTo(HttpStatusCode.OK), trail.Content);
            Assert.That(trail.Content, Does.Not.Contain(first.Secret).And.Not.Contain(second.Secret));
        });
    }

    [Test, Category("AC13"), Category("TP-034"), Category("TC-ROLE-059")]
    public async Task Should_KeepTheRevocationInstant_When_ACiCredentialIsRevokedTwice()
    {
        var credentials = Api.CiCredentials(World.Mara.Session);
        var created = await credentials.CreateAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "first"), HttpStatusCode.Created, Cancellation);
        var revoked = await credentials.RevokeRawAsync(World.Alpha, created.Id, Cancellation);
        var revokedAt = (await credentials.ListAsync(World.Alpha, Cancellation)).Single().RevokedAt;

        var again = await credentials.RevokeRawAsync(World.Alpha, created.Id, Cancellation);

        var after = (await credentials.ListAsync(World.Alpha, Cancellation)).Single().RevokedAt;
        var used = await Api.Projects(created.Secret).GetRawAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(revoked.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), revoked.Content);
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), again.Content);
            Assert.That(revokedAt, Is.Not.Null);
            Assert.That(after, Is.EqualTo(revokedAt));
            Assert.That(used.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), used.Content);
        });
    }

    [Test, Category("AC13"), Category("TP-035"), Category("TC-ROLE-060")]
    public async Task Should_Answer404_When_AManagerOfAnotherProjectManagesTheCredentials()
    {
        var credential = await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", SecretMint.ApiToken(), Cancellation);
        var bruno = Api.CiCredentials(World.Bruno.Session);

        var list = await bruno.ListRawAsync(World.Alpha, Cancellation);
        var create = await bruno.CreateRawAsync(World.Alpha, new CiCredentialInput(expiresAt: null, name: "bruno-ci"), Cancellation);
        var revoke = await bruno.RevokeRawAsync(World.Alpha, credential, Cancellation);

        var tokens = await Api.ApiTokens(World.Ada.Session).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), list.Content);
            Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), create.Content);
            Assert.That(revoke.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), revoke.Content);
            Assert.That(tokens.Select(listed => (listed.Name, listed.RevokedAt)), Is.EqualTo(new[] { ("alpha-ci", (DateTimeOffset?)null) }));
        });
    }

    [Test, Category("AC13"), Category("TP-035"), Category("TC-ROLE-060")]
    public async Task Should_Answer404AndLeaveItLive_When_TheTokenIsAnotherProjectsOrNotACiCredential()
    {
        var sibling = await Seed.ProjectApiTokenAsync(
            World.Company, World.Bruno.Id, RoleIds.AutomationService, World.Beta, "beta-ci", SecretMint.ApiToken(), Cancellation);
        var assistant = await Seed.ProjectApiTokenAsync(
            World.Company, World.Ada.Id, RoleIds.Agent, World.Alpha, "an-assistant", SecretMint.ApiToken(), Cancellation);
        var mara = Api.CiCredentials(World.Mara.Session);

        var other = await mara.RevokeRawAsync(World.Alpha, sibling, Cancellation);
        var notCi = await mara.RevokeRawAsync(World.Alpha, assistant, Cancellation);
        var admin = await Api.CiCredentials(World.Ada.Session).RevokeRawAsync(World.Beta, sibling, Cancellation);

        var tokens = await Api.ApiTokens(World.Ada.Session).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), other.Content);
            Assert.That(notCi.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), notCi.Content);
            Assert.That(admin.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), admin.Content);
            Assert.That(tokens.Single(listed => listed.Name == "an-assistant").RevokedAt, Is.Null);
        });
    }

    [Test, Category("AC13"), Category("TP-044"), Category("TC-ROLE-062")]
    public async Task Should_WorkWhileItsCreatorIsOnTheProjectOnly_When_TheCreatorIsDemotedThenRemoved()
    {
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Nina.Id, World.Alpha, Cancellation);
        var created = await Api.CiCredentials(World.Mara.Session).CreateAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "alpha-ci"), HttpStatusCode.Created, Cancellation);
        var passing = IngestionBodies.Junit(JUnitReportBuilder.Report(JUnitReportBuilder.Case("checkout", "total")));
        var nina = Api.RoleAssignments(World.Nina.Session);

        await nina.ChangeAsync(World.MaraGrant, new RoleAssignmentChange(RoleIds.Member), HttpStatusCode.OK, Cancellation);
        var asMember = await Api.Ingestions(created.Secret).IngestRawAsync(World.Alpha, passing, "build-1", Cancellation);
        var removed = await nina.RevokeRawAsync(World.MaraGrant, Cancellation);
        var offTheProject = await Api.Ingestions(created.Secret).IngestRawAsync(World.Alpha, passing, "build-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(asMember.StatusCode, Is.EqualTo(HttpStatusCode.Created), asMember.Content);
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(offTheProject.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), offTheProject.Content);
        });
    }

    [TestCaseSource(nameof(RefusedCredentials))]
    [Category("AC13"), Category("TP-055"), Category("TC-ROLE-072")]
    public async Task Should_Answer400OnTheFieldAndIssueNoSecret_When_ACredentialFieldIsBad(string name, int? expiresInDays, string field)
    {
        var response = await Api.CiCredentials(World.Mara.Session).CreateRawAsync(
            World.Alpha, new CiCredentialInput(expiresAt: TargetNow.AddDays(expiresInDays ?? 30), name: name), Cancellation);

        var tokens = await Api.ApiTokens(World.Ada.Session).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { field }));
            Assert.That(tokens, Is.Empty);
        });
    }

    [Test, Category("AC13"), Category("TP-055"), Category("TC-ROLE-072")]
    public async Task Should_Answer400OnName_When_ALiveTokenAlreadyHasIt()
    {
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", SecretMint.ApiToken(), Cancellation);

        var response = await Api.CiCredentials(World.Mara.Session).CreateRawAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "alpha-ci"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "name" }));
    }

    [TestCaseSource(nameof(NameBoundaries))]
    [Category("AC13"), Category("TP-055"), Category("TC-ROLE-072")]
    public async Task Should_CreateTheCredential_When_TheNameIsOnABoundary(string name)
    {
        var created = await Api.CiCredentials(World.Mara.Session).CreateAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: name), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Name, Is.EqualTo(name));
            Assert.That(created.ProjectId, Is.EqualTo(World.Alpha));
            Assert.That(created.RoleId, Is.EqualTo(RoleIds.AutomationService));
        });
    }

    [Test, Category("AC13"), Category("TP-034"), Category("TC-ROLE-067")]
    public async Task Should_Answer401AndPostNothing_When_TheCiCredentialHasExpired()
    {
        var expiresAt = TargetNow.AddMinutes(5);
        var created = await Api.CiCredentials(World.Mara.Session).CreateAsync(
            World.Alpha, new CiCredentialInput(expiresAt: expiresAt, name: "short-lived"), HttpStatusCode.Created, Cancellation);
        var report = IngestionBodies.Junit(JUnitReportBuilder.Report(JUnitReportBuilder.Case("checkout", "total", null)));
        var ingestions = Api.Ingestions(created.Secret);
        var before = await ingestions.IngestRawAsync(World.Alpha, report, "build-1", Cancellation);
        await Seed.ExpireApiTokenAsync(World.Company, created.Id, TargetNow.AddSeconds(-1), Cancellation);

        var after = await ingestions.IngestRawAsync(World.Alpha, report, "build-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.ExpiresAt, Is.EqualTo(expiresAt));
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.Created), before.Content);
            Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), after.Content);
        });
    }
}
