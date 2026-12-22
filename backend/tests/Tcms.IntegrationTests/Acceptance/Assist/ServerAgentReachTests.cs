using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>AC5, AC7 and AC11: the server agent is nobody's account and has a Member's reach in its own project.</summary>
[TestFixture]
public sealed class ServerAgentReachTests : AssistTest
{
    private const string AgentEmail = "server-agent@system.invalid";

    [Test, Category("AC7"), Category("AC11"), Category("TP-036")]
    public async Task Should_ListItsOwnProjectOnly()
    {
        var agent = await AgentCredentialAsync();

        var projects = await Ai.Projects(agent).ListAsync(Cancellation);

        Assert.That(projects.Select(p => p.Id), Is.EqualTo(new[] { World.Alpha }));
    }

    [Test, Category("AC4"), Category("AC11"), Category("TP-037")]
    public async Task Should_DoMemberWorkInItsProjectAndNothingElsewhere()
    {
        await Seed.StoryRowAsync(World.Company, World.Beta, "BET-901", "Beta story", Cancellation);
        var agent = await AgentCredentialAsync();
        var story = await Ai.Issues(agent).TypeIdAsync(World.Alpha, "Story", Cancellation);

        var issue = await Ai.Issues(agent).CreateAsync(IssueBodies.New(World.Alpha, story, "By the agent"), Cancellation);
        var comment = await Ai.Issues(agent).CommentRawAsync(issue.Key, "Noted", Cancellation);
        var settings = await Ai.Projects(agent).SaveSettingsRawAsync(
            World.Alpha, new CaseBody().With("requiredPeerReviews", 1).With("editAfterApproval", "RETAIN"), Cancellation);
        var grant = await Ai.RoleAssignments(agent).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina), Cancellation);
        var invite = await Ai.ProjectInvitations(agent).InviteRawAsync(
            World.Alpha, new ProjectInvitationInput("New Person", NewAddress("invitee")), Cancellation);
        var save = await Ai.ServerAgents(agent).SaveRawAsync(World.Alpha, AgentBody(StagedKey()), Cancellation);
        var sibling = await Ai.Issues(agent).GetRawAsync("BET-901", Cancellation);

        Expect(comment, HttpStatusCode.Created);
        Expect(settings, HttpStatusCode.Forbidden);
        Expect(grant, HttpStatusCode.Forbidden);
        Expect(invite, HttpStatusCode.Forbidden);
        Expect(save, HttpStatusCode.Forbidden);
        Expect(sibling, HttpStatusCode.NotFound);
    }

    [Test, Category("AC11"), Category("TP-038")]
    public async Task Should_KeepWorking_When_TheManagerWhoSetItUpHasLeft()
    {
        await SaveAgentAsync(World.Alpha);
        await Rows.ExecuteAsync("DELETE FROM role_assignment WHERE user_id = @user", Cancellation, ("user", World.Mara));
        await Seed.MembershipStateAsync(World.Company, World.Mara, MembershipState.Removed, Cancellation);
        await JobAsync(World.Alpha);

        var claimed = await ClaimAsync();
        var projects = await Ai.Projects(claimed.Credential.Token).ListAsync(Cancellation);

        Assert.That(projects.Select(p => p.Id), Is.EqualTo(new[] { World.Alpha }));
    }

    [Test, Category("AC5"), Category("AC11"), Category("TP-039")]
    public async Task Should_RecordTheAgentAndItsTokenRow_When_ItMakesAChange()
    {
        var suite = await Seed.SuiteAsync(World.Company, World.Alpha, Cancellation);
        var agent = await AgentCredentialAsync();

        var response = await Ai.Cases(agent).CreateJsonRawAsync(
            World.Alpha, CaseBody.NewCase("By the agent", suite), null, Cancellation);

        Expect(response, HttpStatusCode.Created);
        var caseId = ApiClient.Deserialize<TestCase>(response).Id;
        var audit = await Rows.RowsAsync(
            "SELECT a.actor_user_id, t.purpose FROM audit_event a LEFT JOIN api_token t ON t.id = a.actor_token_id "
            + "WHERE a.company_id = @company AND @case = ANY(a.target_ids)",
            Cancellation,
            ("company", World.Company),
            ("case", caseId));
        var createdBy = await Rows.RowsAsync("SELECT created_by FROM test_case WHERE id = @id", Cancellation, ("id", caseId));
        Assert.Multiple(() =>
        {
            Assert.That(audit, Is.Not.Empty);
            Assert.That(audit.Select(row => row["actor_user_id"]), Is.All.EqualTo(ServerAgentUser));
            Assert.That(audit.Select(row => row["purpose"]), Is.All.EqualTo("SERVER_AGENT"));
            Assert.That(createdBy[0]["created_by"], Is.EqualTo(ServerAgentUser));
        });
    }

    // Password sign-in is the only flow of TP-040 with an HTTP entry a test can drive without a provider; there is no
    // password-reset operation.
    [Test, Category("AC11"), Category("TP-040")]
    public async Task Should_AnswerTheServerAgentsSignInLikeAnUnknownUsers()
    {
        var agent = await Ai.Auth.LoginRawAsync(
            new LoginRequestDto { Email = AgentEmail, Password = "Any-password-1!" }, Cancellation);
        var unknown = await Ai.Auth.LoginRawAsync(
            new LoginRequestDto { Email = NewAddress("nobody"), Password = "Any-password-1!" }, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(agent.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), agent.Content);
            Assert.That(agent.StatusCode, Is.EqualTo(unknown.StatusCode));
            Assert.That(ApiClient.Body(agent), Is.EqualTo(ApiClient.Body(unknown)));
        });
    }

    [Test, Category("AC11"), Category("TP-041")]
    public async Task Should_RefuseInvitingOrGrantingTheAgent_AndListItNowhere()
    {
        await SaveAgentAsync(World.Alpha);
        var ada = await SessionAsync(World.Ada);
        var mara = await SessionAsync(World.Mara);

        var projectInvite = await Ai.ProjectInvitations(mara).InviteRawAsync(
            World.Alpha, new ProjectInvitationInput("Server agent", AgentEmail), Cancellation);
        var companyInvite = await Ai.Users(ada).InviteRawAsync(
            new UserInvitationInput("Server agent", AgentEmail), Cancellation);
        var grant = await Ai.RoleAssignments(mara).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: ServerAgentUser),
            Cancellation);
        var users = await Ai.Users(ada).ListRawAsync(Cancellation);
        var grantees = await Ai.Grantees(ada).ListRawAsync("project:read", Cancellation);
        var people = await Ai.Projects(mara).MembersRawAsync(World.Alpha, Cancellation);
        var chart = await Ai.OrgChart(ada).GetRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That((int)projectInvite.StatusCode, Is.InRange(400, 499), projectInvite.Content);
            Assert.That((int)companyInvite.StatusCode, Is.InRange(400, 499), companyInvite.Content);
            Assert.That((int)grant.StatusCode, Is.InRange(400, 499), grant.Content);
        });
        Expect(users, HttpStatusCode.OK);
        Expect(grantees, HttpStatusCode.OK);
        Expect(people, HttpStatusCode.OK);
        Expect(chart, HttpStatusCode.OK);
        Assert.That(
            new[] { users.Content, grantees.Content, people.Content, chart.Content },
            Has.None.Contains(ServerAgentUser.ToString("D")));
    }

    [Test, Category("AC8"), Category("AC11"), Category("TP-042")]
    public async Task Should_RefuseTheCredential_When_TheAgentIsRemoved()
    {
        var agent = await AgentCredentialAsync();
        Expect(
            await Ai.ServerAgents(await SessionAsync(World.Mara)).RemoveRawAsync(World.Alpha, Cancellation),
            HttpStatusCode.NoContent);

        var response = await Ai.Projects(agent).GetRawAsync(World.Alpha, Cancellation);

        Expect(response, HttpStatusCode.Unauthorized);
    }

    // No operation deletes a project (it is archived), so the delete is the database's, which is what cascades.
    [Test, Category("AC11"), Category("TP-043")]
    public async Task Should_DropSettingsTokenRowAndJobs_When_TheProjectIsDeleted()
    {
        var agent = await AgentCredentialAsync();
        await JobAsync(World.Alpha);
        await Rows.ExecuteAsync("DELETE FROM project WHERE id = @project", Cancellation, ("project", World.Alpha));

        var response = await Ai.Projects(agent).GetRawAsync(World.Alpha, Cancellation);

        Expect(response, HttpStatusCode.Unauthorized);
        var jobs = await Rows.CountAsync("SELECT count(*) FROM ai_job WHERE project_id = @p", Cancellation, ("p", World.Alpha));
        var agents = await Rows.AgentsOfAsync(World.Alpha, Cancellation);
        var tokens = await Rows.TokensAsync(World.Company, "SERVER_AGENT", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(jobs, Is.Zero);
            Assert.That(agents, Is.Empty);
            Assert.That(tokens, Is.Empty);
        });
    }

    [Test, Category("AC7"), Category("AC11"), Category("TP-044")]
    public async Task Should_Answer404_When_OneCompanysAgentReadsAnothersProject()
    {
        await SaveAgentAsync(World.UmbraProject);
        var agent = await AgentCredentialAsync();

        var response = await Ai.Projects(agent).GetRawAsync(World.UmbraProject, Cancellation);

        Expect(response, HttpStatusCode.NotFound);
        var acme = await Rows.TokensAsync(World.Company, "SERVER_AGENT", Cancellation);
        var umbra = await Rows.TokensAsync(World.Umbra, "SERVER_AGENT", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(acme.Select(row => row["project_id"]), Is.EqualTo(new object[] { World.Alpha }));
            Assert.That(umbra.Select(row => row["project_id"]), Is.EqualTo(new object[] { World.UmbraProject }));
        });
    }

    [Test, Category("AC11"), Category("TP-045")]
    public async Task Should_HoldOneSeededAgentAccount_AndCallEveryoneElseAPerson()
    {
        var agents = await Rows.RowsAsync(
            "SELECT id, email, canonical_name, status, password_hash, kind FROM app_user WHERE kind <> 'PERSON'", Cancellation);

        Assert.That(agents, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(agents[0]["id"], Is.EqualTo(ServerAgentUser));
            Assert.That(agents[0]["email"]!.ToString(), Is.EqualTo(AgentEmail));
            Assert.That(agents[0]["canonical_name"], Is.EqualTo("Server agent"));
            Assert.That(agents[0]["status"], Is.EqualTo("ACTIVE"));
            Assert.That(agents[0]["password_hash"], Is.Null);
            Assert.That(agents[0]["kind"], Is.EqualTo("SERVER_AGENT"));
        });
    }
}
