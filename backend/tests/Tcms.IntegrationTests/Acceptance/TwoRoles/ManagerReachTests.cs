using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// AC3, AC4 and AC17 of <c>docs/specs/2026-12-12-two-project-roles-design.md</c>, with the people half of AC2: what a
/// Manager, a Company Admin and an Instance Admin may do, what a Member may only read (TP-012, TP-020, TP-023–TP-025,
/// TP-041, TP-045, TP-046).
/// </summary>
[TestFixture]
public sealed class ManagerReachTests : TwoRolesTest
{
    private static readonly TestCaseData[] ProjectOutsiders =
    [
        new TestCaseData((Func<Seed, Guid, Guid, CancellationToken, Task>)(async (seed, company, person, cancellationToken) =>
            await seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, person, cancellationToken))).SetArgDisplayNames("Company Admin"),
        new TestCaseData((Func<Seed, Guid, Guid, CancellationToken, Task>)((seed, _, person, cancellationToken) =>
            seed.InstanceAdminAsync(person, cancellationToken))).SetArgDisplayNames("Instance Admin"),
    ];

    [Test, Category("AC17"), Category("AC9"), Category("TP-012"), Category("TC-ROLE-015")]
    public async Task Should_ListEveryGrantThatReachesTheProject_When_AMemberReadsWhoIsOnIt()
    {
        var tess = await People.PersonAsync(World.Company, "Tess");
        var owen = await People.PersonAsync(World.Company, "Owen");
        var guild = await Seed.TeamAsync(World.Company, "QA Guild", Cancellation);
        await Seed.TeamMemberAsync(World.Company, guild, tess.Id, Cancellation);
        var guildGrant = await Seed.TeamProjectGrantAsync(World.Company, RoleIds.Member, guild, World.Alpha, Cancellation);
        var owenGrant = await Seed.CompanyGrantAsync(World.Company, RoleIds.Member, owen.Id, Cancellation);
        var milo = World.Milo.Session;

        var onTheProject = await Api.RoleAssignments(milo).ListAsync(World.Alpha, Cancellation);
        var everywhere = await Api.RoleAssignments(milo).ListAsync(null, Cancellation);
        var roles = await Api.Roles(milo).ListAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(onTheProject.Select(grant => grant.Id), Is.EquivalentTo(new[] { World.MaraGrant, World.MiloGrant, guildGrant }));
            Assert.That(everywhere.Select(grant => grant.Id), Is.SupersetOf(new[] { owenGrant, World.AdaGrant }));
            Assert.That(roles.Select(role => role.Name), Does.Contain("Manager").And.Contains("Member"));
        });
    }

    [Test, Category("AC2"), Category("TP-020"), Category("TC-ROLE-023")]
    public async Task Should_Answer403AndChangeNothing_When_AMemberManagesPeopleOrCiCredentials()
    {
        var token = SecretMint.ApiToken();
        var credential = await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", token, Cancellation);
        var grantsBefore = await Access.GrantCountAsync(World.Company, Cancellation);
        var milo = World.Milo.Session;

        var add = await Api.RoleAssignments(milo).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id), Cancellation);
        var change = await Api.RoleAssignments(milo).ChangeRawAsync(
            World.MiloGrant, new RoleAssignmentChange(RoleIds.Manager), Cancellation);
        var remove = await Api.RoleAssignments(milo).RevokeRawAsync(World.MaraGrant, Cancellation);
        var invite = await Api.ProjectInvitations(milo).InviteRawAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Sam Lee", email: NewAddress("sam")), Cancellation);
        var list = await Api.CiCredentials(milo).ListRawAsync(World.Alpha, Cancellation);
        var create = await Api.CiCredentials(milo).CreateRawAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "milo-ci"), Cancellation);
        var revoke = await Api.CiCredentials(milo).RevokeRawAsync(World.Alpha, credential, Cancellation);

        var grantsAfter = await Access.GrantCountAsync(World.Company, Cancellation);
        var tokens = await Api.ApiTokens(World.Ada.Session).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(add.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), add.Content);
            Assert.That(change.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), change.Content);
            Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), remove.Content);
            Assert.That(invite.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), invite.Content);
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), list.Content);
            Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), create.Content);
            Assert.That(revoke.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), revoke.Content);
            Assert.That(grantsAfter, Is.EqualTo(grantsBefore));
            Assert.That(tokens.Select(listed => (listed.Name, listed.RevokedAt)), Is.EqualTo(new[] { ("alpha-ci", (DateTimeOffset?)null) }));
        });
    }

    [Test, Category("AC3"), Category("TP-023"), Category("TC-ROLE-026")]
    public async Task Should_SaveSettingsBoardAndWorkflow_When_TheCallerIsAManager()
    {
        var statuses = await TrackerRows.StatusesAsync(World.Company, World.Alpha, Cancellation);
        var column = BoardInputs.Column("Everything else", statuses, null, "New");
        var workflow = await Api.Workflows(World.Mara.Session).GetAsync(World.Alpha, Cancellation);
        var mara = World.Mara.Session;

        var settings = await Api.Projects(mara).SaveSettingsRawAsync(
            World.Alpha, SettingsBodies.OnePeerReview(), Cancellation);
        var board = await Api.Boards(mara).CreateRawAsync(
            World.Alpha, new BoardInput([column], "Mara's board", SwimlaneBy.NONE), Cancellation);
        var moved = await Api.Workflows(mara).PutRawAsync(World.Alpha, workflow.WithFirstStatusLast(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(settings.StatusCode, Is.EqualTo(HttpStatusCode.OK), settings.Content);
            Assert.That(board.StatusCode, Is.EqualTo(HttpStatusCode.Created), board.Content);
            Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.OK), moved.Content);
        });
    }

    [Test, Category("AC3"), Category("TP-023"), Category("TC-ROLE-026")]
    public async Task Should_PublishAReleaseAndReadTheAuditTrail_When_TheCallerIsAManager()
    {
        var release = await Content.ReleaseAsync();

        var publish = await Api.Releases(World.Mara.Session).PublishRawAsync(release, Cancellation);
        var audit = await Api.AuditEvents(World.Mara.Session).ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(publish.StatusCode, Is.EqualTo(HttpStatusCode.OK), publish.Content);
            Assert.That(audit.StatusCode, Is.EqualTo(HttpStatusCode.OK), audit.Content);
        });
    }

    [Test, Category("AC3"), Category("TP-023"), Category("TC-ROLE-026")]
    public async Task Should_ReadEditAndApproveOthersTimeAndStaff_When_TheCallerIsAManager()
    {
        var issue = await Content.TimedIssueAsync(501);
        var day = DateOnly.FromDateTime(TargetNow.UtcDateTime);
        var miloSheets = Api.Timesheets(World.Milo.Session);
        var entry = await miloSheets.LogAsync(TimeEntryBodies.Issue(issue, day, 1), Cancellation);
        var mara = World.Mara.Session;

        var edit = await Api.Timesheets(mara).AmendRawAsync(entry.Id, TimeEntryBodies.Issue(issue, day, 2), Cancellation);
        await miloSheets.SubmitAsync(entry.PeriodId, Cancellation);
        var read = await Api.Timesheets(mara).GetRawAsync(entry.PeriodId, Cancellation);
        var approve = await Api.Timesheets(mara).DecideRawAsync(
            entry.PeriodId, new TimesheetDecisionInput(TimesheetDecisionInputDecision.APPROVE, null), Cancellation);
        var staffing = await Api.Allocations(mara).StaffingRawAsync(World.Alpha, day, day.AddDays(7), Cancellation);
        var allocate = await Api.Allocations(mara).CreateRawAsync(
            World.Alpha,
            new AllocationInput(CalendarDay.Of(day.AddDays(7)), null, 50, World.Milo.Id, CalendarDay.Of(day)),
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.OK), edit.Content);
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), read.Content);
            Assert.That(approve.StatusCode, Is.EqualTo(HttpStatusCode.OK), approve.Content);
            Assert.That(staffing.StatusCode, Is.EqualTo(HttpStatusCode.OK), staffing.Content);
            Assert.That(allocate.StatusCode, Is.EqualTo(HttpStatusCode.Created), allocate.Content);
        });
    }

    [Test, Category("AC3"), Category("TP-023"), Category("TC-ROLE-026")]
    public async Task Should_EditACaseAndCloseARun_When_TheCallerIsAManager()
    {
        var testCase = await Content.CaseAsync(await Content.SuiteAsync());
        var runs = Api.Runs(World.Mara.Session);

        var edited = await Api.Cases(World.Mara.Session).UpdateJsonAsync(
            World.Alpha, testCase.Id, CaseBody.Delta("Refund over limit is refused, edited"), null, HttpStatusCode.OK, Cancellation);
        var statuses = await Api.Projects(World.Mara.Session).StatusesAsync(World.Alpha, Cancellation);
        var run = await runs.CreateAsync(
            World.Alpha, RunBodies.OnCases("Manager run", testCase.Id), null, HttpStatusCode.Created, Cancellation);
        var execution = (await runs.GetAsync(World.Alpha, run.Id, HttpStatusCode.OK, Cancellation)).Executions.Single();
        await runs.RecordAsync(
            World.Alpha, run.Id, execution.Id, ResultBodies.Verdict(statuses.Single(status => status.Name == "Passed").Id),
            null, HttpStatusCode.OK, Cancellation);
        var closed = await runs.SetStatusAsync(
            World.Alpha, run.Id, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edited.Title, Is.EqualTo("Refund over limit is refused, edited"));
            Assert.That(closed.Status, Is.EqualTo(TestRunStatus.COMPLETED));
        });
    }

    [Test, Category("AC4"), Category("TP-024"), Category("TC-ROLE-051")]
    public async Task Should_TakeEffectOnTheNextRequest_When_AManagerAddsPromotesDemotesAndRemovesAPerson()
    {
        var grants = Api.RoleAssignments(World.Mara.Session);
        var nina = World.Nina.Session;
        var asMember = new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id);
        var change = SettingsBodies.OnePeerReview();

        var added = await grants.GrantAsync(asMember, HttpStatusCode.Created, Cancellation);
        var opened = await Api.Projects(nina).GetRawAsync(World.Alpha, Cancellation);
        var again = await grants.GrantAsync(asMember, HttpStatusCode.OK, Cancellation);
        await grants.ChangeAsync(added.Id, new RoleAssignmentChange(RoleIds.Manager), HttpStatusCode.OK, Cancellation);
        var savedAsManager = await Api.Projects(nina).SaveSettingsRawAsync(World.Alpha, change, Cancellation);
        await grants.ChangeAsync(added.Id, new RoleAssignmentChange(RoleIds.Member), HttpStatusCode.OK, Cancellation);
        var savedAsMember = await Api.Projects(nina).SaveSettingsRawAsync(World.Alpha, change, Cancellation);
        var removed = await grants.RevokeRawAsync(added.Id, Cancellation);
        var openedAfter = await Api.Projects(nina).GetRawAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.OK), opened.Content);
            Assert.That(again.Id, Is.EqualTo(added.Id));
            Assert.That(savedAsManager.StatusCode, Is.EqualTo(HttpStatusCode.OK), savedAsManager.Content);
            Assert.That(savedAsMember.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), savedAsMember.Content);
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(openedAfter.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), openedAfter.Content);
        });
    }

    [Test, Category("AC4"), Category("TP-024"), Category("TC-ROLE-051")]
    public async Task Should_OpenAndCloseTheProject_When_AManagerAddsAndRemovesATeam()
    {
        var floaters = await Seed.TeamAsync(World.Company, "Floaters", Cancellation);
        await Seed.TeamMemberAsync(World.Company, floaters, World.Nina.Id, Cancellation);
        var grants = Api.RoleAssignments(World.Mara.Session);

        var added = await grants.GrantAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: floaters, userId: null),
            HttpStatusCode.Created, Cancellation);
        var opened = await Api.Projects(World.Nina.Session).GetRawAsync(World.Alpha, Cancellation);
        var removed = await grants.RevokeRawAsync(added.Id, Cancellation);
        var openedAfter = await Api.Projects(World.Nina.Session).GetRawAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.OK), opened.Content);
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(openedAfter.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), openedAfter.Content);
        });
    }

    [TestCaseSource(nameof(ProjectOutsiders))]
    [Category("AC3"), Category("AC13"), Category("TP-025"), Category("TC-ROLE-027")]
    public async Task Should_RunTheProject_When_AnAdministratorHoldsNoGrantOnIt(
        Func<Seed, Guid, Guid, CancellationToken, Task> makeAdministrator)
    {
        var admin = await People.PersonAsync(World.Company, "Ivan");
        await makeAdministrator(Seed, World.Company, admin.Id, Cancellation);
        var credentials = Api.CiCredentials(admin.Session);

        var settings = await Api.Projects(admin.Session).SaveSettingsRawAsync(
            World.Alpha, SettingsBodies.OnePeerReview(), Cancellation);
        var add = await Api.RoleAssignments(admin.Session).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id), Cancellation);
        var created = await credentials.CreateAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "admin-ci"), HttpStatusCode.Created, Cancellation);
        var revoked = await credentials.RevokeRawAsync(World.Alpha, created.Id, Cancellation);
        var audit = await Api.AuditEvents(admin.Session).ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(settings.StatusCode, Is.EqualTo(HttpStatusCode.OK), settings.Content);
            Assert.That(add.StatusCode, Is.EqualTo(HttpStatusCode.Created), add.Content);
            Assert.That(revoked.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), revoked.Content);
            Assert.That(audit.StatusCode, Is.EqualTo(HttpStatusCode.OK), audit.Content);
        });
    }

    [Test, Category("AC4"), Category("TP-041"), Category("TC-ROLE-055")]
    public async Task Should_Answer409AlreadyOnProject_When_ASecondDirectRoleIsGranted()
    {
        var grants = Api.RoleAssignments(World.Ada.Session);

        var second = await grants.GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Manager, teamId: null, userId: World.Milo.Id), Cancellation);
        var companyWide = await grants.GrantRawAsync(
            new RoleAssignmentInput(projectId: null, roleId: RoleIds.Member, teamId: null, userId: World.Milo.Id), Cancellation);

        var held = await Api.RoleAssignments(World.Ada.Session).ListAsync(null, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), second.Content);
            Assert.That(ApiClient.Deserialize<Problem>(second).Type, Is.EqualTo("already-on-project"));
            Assert.That(companyWide.StatusCode, Is.EqualTo(HttpStatusCode.Created), companyWide.Content);
            Assert.That(
                held.Where(grant => grant.User?.Id == World.Milo.Id).Select(grant => (grant.ProjectId, grant.Role.Id)),
                Is.EquivalentTo(new[] { ((Guid?)World.Alpha, RoleIds.Member), ((Guid?)null, RoleIds.Member) }));
        });
    }

    [Test, Category("AC4"), Category("AC13"), Category("TP-045"), Category("TC-ROLE-066")]
    public async Task Should_Answer404AndWriteNothing_When_AnotherCompanyUsesTheProjectsIds()
    {
        var vertex = await People.CompanyAsync("Vertex");
        var vera = await People.PersonAsync(vertex, "Vera");
        await Seed.CompanyGrantAsync(vertex, RoleIds.CompanyAdmin, vera.Id, Cancellation);
        await Seed.CompanyReadBaselineAsync(vertex, Cancellation);
        var credential = await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", SecretMint.ApiToken(), Cancellation);
        var grantsBefore = await Access.GrantCountAsync(World.Company, Cancellation);

        var invite = await Api.ProjectInvitations(vera.Session).InviteRawAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Sam Lee", email: NewAddress("sam")), Cancellation);
        var add = await Api.RoleAssignments(vera.Session).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: vera.Id), Cancellation);
        var change = await Api.RoleAssignments(vera.Session).ChangeRawAsync(
            World.MiloGrant, new RoleAssignmentChange(RoleIds.Manager), Cancellation);
        var remove = await Api.RoleAssignments(vera.Session).RevokeRawAsync(World.MiloGrant, Cancellation);
        var list = await Api.CiCredentials(vera.Session).ListRawAsync(World.Alpha, Cancellation);
        var create = await Api.CiCredentials(vera.Session).CreateRawAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "vertex-ci"), Cancellation);
        var revoke = await Api.CiCredentials(vera.Session).RevokeRawAsync(World.Alpha, credential, Cancellation);

        var grantsAfter = await Access.GrantCountAsync(World.Company, Cancellation);
        var tokens = await Api.ApiTokens(World.Ada.Session).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(invite.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), invite.Content);
            Assert.That(add.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), add.Content);
            Assert.That(change.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), change.Content);
            Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), remove.Content);
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), list.Content);
            Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), create.Content);
            Assert.That(revoke.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), revoke.Content);
            Assert.That(grantsAfter, Is.EqualTo(grantsBefore));
            Assert.That(tokens.Select(listed => (listed.Name, listed.RevokedAt)), Is.EqualTo(new[] { ("alpha-ci", (DateTimeOffset?)null) }));
        });
    }

    [Test, Category("AC4"), Category("TP-045"), Category("TC-ROLE-066")]
    public async Task Should_ShowNoGrantAndRefuseEveryWrite_When_ThePersonIsOnNoProject()
    {
        var grantsBefore = await Access.GrantCountAsync(World.Company, Cancellation);
        var nina = World.Nina.Session;

        var seen = await Api.RoleAssignments(nina).ListAsync(World.Alpha, Cancellation);
        var add = await Api.RoleAssignments(nina).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id), Cancellation);
        var invite = await Api.ProjectInvitations(nina).InviteRawAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Sam Lee", email: NewAddress("sam")), Cancellation);
        var create = await Api.CiCredentials(nina).CreateRawAsync(
            World.Alpha, new CiCredentialInput(expiresAt: null, name: "nina-ci"), Cancellation);

        var grantsAfter = await Access.GrantCountAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.Empty);
            Assert.That(add.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), add.Content);
            Assert.That(invite.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), invite.Content);
            Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), create.Content);
            Assert.That(grantsAfter, Is.EqualTo(grantsBefore));
        });
    }

    [Test, Category("AC4"), Category("AC11"), Category("TP-046"), Category("TC-ROLE-063")]
    public async Task Should_LoseTheProjectOnTheNextRequest_When_APersonLeavesAGrantedTeam()
    {
        var tess = await People.PersonAsync(World.Company, "Tess");
        var guild = await Seed.TeamAsync(World.Company, "QA Guild", Cancellation);
        await Seed.TeamMemberAsync(World.Company, guild, tess.Id, Cancellation);
        await Seed.TeamProjectGrantAsync(World.Company, RoleIds.Member, guild, World.Alpha, Cancellation);
        await Seed.CompanyReadBaselineAsync(World.Company, Cancellation);
        var assistant = await Api.Assistants(tess.Session).ConnectAsync(
            new AssistantInput("tess-bot", null), HttpStatusCode.Created, Cancellation);
        var before = await Api.Projects(assistant.Secret).GetRawAsync(World.Alpha, Cancellation);

        var left = await Api.Teams(World.Ada.Session).RemoveMemberRawAsync(guild, tess.Id, Cancellation);

        var session = await Api.Projects(await IssuedSessionAsync(tess.Id, World.Company)).GetRawAsync(World.Alpha, Cancellation);
        var bot = await Api.Projects(assistant.Secret).GetRawAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
            Assert.That(left.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), left.Content);
            Assert.That(session.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), session.Content);
            Assert.That(bot.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), bot.Content);
        });
    }

    [Test, Category("AC4"), Category("TP-046"), Category("TC-ROLE-064")]
    public async Task Should_KeepTheTeamsAccess_When_APersonsDirectGrantIsRemoved()
    {
        var testCase = await Content.CaseAsync(await Content.SuiteAsync());
        var guild = await Seed.TeamAsync(World.Company, "QA Guild", Cancellation);
        await Seed.TeamMemberAsync(World.Company, guild, World.Milo.Id, Cancellation);
        var guildGrant = await Seed.TeamProjectGrantAsync(World.Company, RoleIds.Member, guild, World.Alpha, Cancellation);
        var grants = Api.RoleAssignments(World.Mara.Session);

        var removed = await grants.RevokeRawAsync(World.MiloGrant, Cancellation);

        var listed = await grants.ListAsync(World.Alpha, Cancellation);
        var edited = await Api.Cases(World.Milo.Session).UpdateJsonRawAsync(
            World.Alpha, testCase.Id, CaseBody.Delta("Still editable"), null, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(listed.Select(grant => grant.Id), Is.EquivalentTo(new[] { World.MaraGrant, guildGrant }));
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.OK), edited.Content);
        });
    }
}
