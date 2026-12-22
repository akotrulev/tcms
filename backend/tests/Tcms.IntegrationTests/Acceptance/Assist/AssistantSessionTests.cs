using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>AC4, AC5 and AC7: the in-app assistant's 15-minute credential.</summary>
[TestFixture]
public sealed class AssistantSessionTests : AssistTest
{
    [Test, Category("AC2"), Category("AC4"), Category("TP-020")]
    public async Task Should_GiveAFifteenMinuteAssistantBearer_When_ASignedInPersonOpensASession()
    {
        var credential = await OpenSessionAsync(World.Milo, null);

        Assert.Multiple(() =>
        {
            Assert.That(credential.Token.Split('.'), Has.Length.EqualTo(3));
            Assert.That(Segment(credential.Token, 0).GetProperty("typ").GetString(), Is.EqualTo("at+assist"));
            Assert.That(credential.ExpiresAt, Is.EqualTo(Now.AddMinutes(15)).Within(TimeSpan.FromSeconds(1)));
        });
    }

    [Category("AC7"), Category("TP-021")]
    [TestCase("readable", HttpStatusCode.OK)]
    [TestCase("no grant", HttpStatusCode.NotFound)]
    [TestCase("other company", HttpStatusCode.NotFound)]
    [TestCase("unknown", HttpStatusCode.NotFound)]
    [TestCase("malformed", HttpStatusCode.BadRequest)]
    public async Task Should_BindOnlyAProjectThePersonCanRead(string project, HttpStatusCode expected)
    {
        var projectId = project switch
        {
            "readable" => World.Alpha.ToString("D"),
            "no grant" => World.Beta.ToString("D"),
            "other company" => World.UmbraProject.ToString("D"),
            "unknown" => Ids.NewId().ToString("D"),
            _ => "not-a-project",
        };

        var response = await Ai.Assist(await SessionAsync(World.Mara)).OpenSessionRawAsync(projectId, Cancellation);

        Expect(response, expected);
    }

    [Test, Category("AC4"), Category("AC7"), Category("TP-022")]
    public async Task Should_ReachNoMoreThanAMember_When_AManagersCredentialIsComparedWithSessions()
    {
        var mara = await SessionAsync(World.Mara);
        var sessionProjects = await Ai.Projects(mara).ListAsync(Cancellation);
        var memberKeys = await Ai.Me(await SessionAsync(World.Milo)).PermissionKeysAsync(World.Alpha, Cancellation);
        var unbound = (await OpenSessionAsync(World.Mara, null)).Token;
        var bound = (await OpenSessionAsync(World.Mara, World.Alpha)).Token;

        var unboundProjects = await Ai.Projects(unbound).ListAsync(Cancellation);
        var boundProjects = await Ai.Projects(bound).ListAsync(Cancellation);
        var keys = await Ai.Me(bound).PermissionKeysAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unboundProjects.Select(p => p.Id), Is.EquivalentTo(sessionProjects.Select(p => p.Id)));
            Assert.That(boundProjects.Select(p => p.Id), Is.EqualTo(new[] { World.Alpha }));
            Assert.That(keys, Is.SubsetOf(memberKeys));
            Assert.That(keys, Does.Contain("project:read").And.Contain("project:contribute"));
            Assert.That(keys, Has.None.EqualTo("project:settings"));
        });
    }

    [Test, Category("AC4"), Category("TP-023")]
    public async Task Should_DoMemberWorkOnly_When_AManagersCredentialWrites()
    {
        var bot = (await OpenSessionAsync(World.Mara, World.Alpha)).Token;
        var story = await Ai.Issues(bot).TypeIdAsync(World.Alpha, "Story", Cancellation);

        var settings = await Ai.Projects(bot).SaveSettingsRawAsync(
            World.Alpha, new CaseBody().With("requiredPeerReviews", 1).With("editAfterApproval", "RETAIN"), Cancellation);
        var grant = await Ai.RoleAssignments(bot).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina), Cancellation);
        var invite = await Ai.ProjectInvitations(bot).InviteRawAsync(
            World.Alpha, new ProjectInvitationInput("New Person", NewAddress("invitee")), Cancellation);
        var agent = await Ai.ServerAgents(bot).SaveRawAsync(World.Alpha, AgentBody(StagedKey()), Cancellation);
        var issue = await Ai.Issues(bot).CreateRawAsync(IssueBodies.New(World.Alpha, story, "By assistant"), null, Cancellation);

        Expect(settings, HttpStatusCode.Forbidden);
        Expect(grant, HttpStatusCode.Forbidden);
        Expect(invite, HttpStatusCode.Forbidden);
        Expect(agent, HttpStatusCode.Forbidden);
        Expect(issue, HttpStatusCode.Created);
    }

    [Test, Category("AC4"), Category("AC7"), Category("TP-024")]
    public async Task Should_StayInItsProject_When_ThePersonAlsoReadsAnother()
    {
        var person = await SessionAsync(World.Bo);
        var bot = (await OpenSessionAsync(World.Bo, World.Alpha)).Token;

        var through = await Ai.Projects(bot).GetRawAsync(World.Beta, Cancellation);
        var direct = await Ai.Projects(person).GetRawAsync(World.Beta, Cancellation);

        Expect(through, HttpStatusCode.NotFound);
        Expect(direct, HttpStatusCode.OK);
    }

    // TP-025's "reader" has no persona (no role holds project:read without project:contribute): a person with no grant on the
    // project stands in for it.
    [Test, Category("AC4"), Category("AC7"), Category("TP-025")]
    public async Task Should_DoNoMoreThanThePerson_When_ThePersonCannotContribute()
    {
        var story = await Ai.Issues(await SessionAsync(World.Mara)).TypeIdAsync(World.Alpha, "Story", Cancellation);
        var body = IssueBodies.New(World.Alpha, story, "Not allowed");
        var own = await Ai.Issues(await SessionAsync(World.Nina)).CreateRawAsync(body, null, Cancellation);
        var bot = (await OpenSessionAsync(World.Nina, null)).Token;

        var response = await Ai.Issues(bot).CreateRawAsync(body, null, Cancellation);

        Expect(response, own.StatusCode);
        Assert.That((int)own.StatusCode, Is.GreaterThanOrEqualTo(400), own.Content);
    }

    [Test, Category("AC7"), Category("TP-026")]
    public async Task Should_Answer404_When_TheCredentialReadsAnotherCompanysRecords()
    {
        await Seed.StoryRowAsync(World.Umbra, World.UmbraProject, "UMB-901", "Umbra story", Cancellation);
        var suite = await Seed.SuiteAsync(World.Umbra, World.UmbraProject, Cancellation);
        var testCase = await Seed.CaseAsync(World.Umbra, World.UmbraProject, suite, "Umbra case", Cancellation);
        await Seed.DraftDocPageAsync(World.Umbra, World.UmbraProject, "DP-901", Cancellation);
        var page = await Rows.RowsAsync(
            "SELECT id FROM doc_page WHERE company_id = @company", Cancellation, ("company", World.Umbra));
        var run = await Seed.RunAsync(World.Umbra, World.UmbraProject, new RunRow("TR-901", 901), Cancellation);
        var reads = Ai.Operations((await OpenSessionAsync(World.Mara, null)).Token);
        var umbra = World.UmbraProject.ToString("D");

        var issue = await reads.SendRawAsync(Method.Get, "/api/v1/issues/UMB-901", Cancellation);
        var caseRead = await reads.SendRawAsync(Method.Get, $"/api/v1/projects/{umbra}/cases/{testCase:D}", Cancellation);
        var runRead = await reads.SendRawAsync(Method.Get, $"/api/v1/projects/{umbra}/runs/{run:D}", Cancellation);
        var pageRead = await reads.SendRawAsync(Method.Get, $"/api/v1/projects/{umbra}/doc-pages/{page[0]["id"]}", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(issue.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "issue");
            Assert.That(caseRead.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "case");
            Assert.That(runRead.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "run");
            Assert.That(pageRead.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "doc page");
        });
    }

    [Test, Category("AC4"), Category("TP-027")]
    public async Task Should_ExpireAtFifteenMinutes_AndGiveAFreshOne()
    {
        var bot = (await OpenSessionAsync(World.Mara, null)).Token;

        Host.Time.Advance(TimeSpan.FromSeconds(899));
        var before = await Ai.Projects(bot).ListRawAsync(Cancellation);
        Host.Time.Advance(TimeSpan.FromSeconds(1));
        var at = await Ai.Projects(bot).ListRawAsync(Cancellation);
        var fresh = (await OpenSessionAsync(World.Mara, null)).Token;
        var again = await Ai.Projects(fresh).ListRawAsync(Cancellation);

        Expect(before, HttpStatusCode.OK);
        Expect(at, HttpStatusCode.Unauthorized);
        Expect(again, HttpStatusCode.OK);
    }

    [Category("AC23"), Category("TP-028")]
    [TestCase("credential opens a session")]
    [TestCase("session proves an assistant")]
    [TestCase("credential proves an assistant")]
    [TestCase("assistant token opens a session")]
    public async Task Should_KeepTheTwoBearersApart(string attempt)
    {
        var response = attempt switch
        {
            "credential opens a session" => await Ai.Assist((await OpenSessionAsync(World.Mara, null)).Token)
                .OpenSessionRawAsync(null, Cancellation),
            "session proves an assistant" => await Ai.Assist(await SessionAsync(World.Mara)).CurrentRawAsync(Cancellation),
            "credential proves an assistant" => await Ai.Assist((await OpenSessionAsync(World.Mara, null)).Token)
                .CurrentRawAsync(Cancellation),
            _ => await Ai.Assist((await AssistantAsync(World.Mara, null)).Secret).OpenSessionRawAsync(null, Cancellation),
        };

        Expect(response, HttpStatusCode.Forbidden);
    }

    // OQ4 assumption: reach is checked on every request, so a credential already issued stops at once.
    [Test, Category("AC7"), Category("TP-029")]
    public async Task Should_RefuseTheNextSessionAndTheIssuedCredential_When_AccessIsLost()
    {
        var bot = (await OpenSessionAsync(World.Milo, World.Alpha)).Token;
        await Seed.DeleteGrantAsync(World.Company, World.MiloGrant, Cancellation);

        var next = await Ai.Assist(await SessionAsync(World.Milo)).OpenSessionRawAsync(World.Alpha.ToString("D"), Cancellation);
        var issued = await Ai.Projects(bot).GetRawAsync(World.Alpha, Cancellation);

        Expect(next, HttpStatusCode.NotFound);
        Expect(issued, HttpStatusCode.NotFound);
    }

    // The row names an issue; a case is used because case creation is certainly audited.
    [Test, Category("AC5"), Category("TP-030")]
    public async Task Should_RecordThePersonAndTheInAppToken_When_TheAssistantMakesAChange()
    {
        var suite = await Seed.SuiteAsync(World.Company, World.Alpha, Cancellation);
        var person = await SessionAsync(World.Milo);
        var bot = (await OpenSessionAsync(World.Milo, World.Alpha)).Token;

        var byHand = await Ai.Cases(person).CreateJsonRawAsync(World.Alpha, CaseBody.NewCase("By hand", suite), null, Cancellation);
        var byBot = await Ai.Cases(bot).CreateJsonRawAsync(World.Alpha, CaseBody.NewCase("By assistant", suite), null, Cancellation);

        Expect(byHand, HttpStatusCode.Created);
        Expect(byBot, HttpStatusCode.Created);
        var botCase = ApiClient.Deserialize<TestCase>(byBot).Id;
        const string Actors =
            "SELECT a.actor_user_id, t.purpose FROM audit_event a LEFT JOIN api_token t ON t.id = a.actor_token_id "
            + "WHERE a.company_id = @company AND @case = ANY(a.target_ids)";
        var assistant = await Rows.RowsAsync(Actors, Cancellation, ("company", World.Company), ("case", botCase));
        var hand = await Rows.RowsAsync(
            Actors, Cancellation, ("company", World.Company), ("case", ApiClient.Deserialize<TestCase>(byHand).Id));
        var createdBy = await Rows.RowsAsync("SELECT created_by FROM test_case WHERE id = @id", Cancellation, ("id", botCase));

        Assert.Multiple(() =>
        {
            Assert.That(assistant, Is.Not.Empty);
            Assert.That(assistant.Select(row => row["actor_user_id"]), Is.All.EqualTo(World.Milo));
            Assert.That(assistant.Select(row => row["purpose"]), Is.All.EqualTo("IN_APP_ASSISTANT"));
            Assert.That(hand.Select(row => row["purpose"]), Is.All.Null);
            Assert.That(createdBy[0]["created_by"], Is.EqualTo(World.Milo));
        });
    }

    [Test, Category("AC5"), Category("AC23"), Category("TP-031")]
    public async Task Should_KeepOneSecretlessTokenRowPerPersonAndProject_When_SessionsAreOpened()
    {
        await OpenSessionAsync(World.Milo, World.Alpha);
        await OpenSessionAsync(World.Milo, World.Alpha);
        await OpenSessionAsync(World.Milo, World.Alpha);
        await OpenSessionAsync(World.Milo, null);

        var rows = await Rows.TokensAsync(World.Company, "IN_APP_ASSISTANT", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                rows.Select(row => row["name"]),
                Is.EquivalentTo(new[]
                {
                    $"In-app assistant {World.Milo:D}/{World.Alpha:D}",
                    $"In-app assistant {World.Milo:D}/-",
                }));
            Assert.That(rows.Select(row => row["role_id"]), Is.All.EqualTo(RoleIds.Agent));
            Assert.That(rows.Select(row => row["token_prefix"]), Is.All.EqualTo("ai"));
            Assert.That(rows.Select(row => row["expires_at"]), Is.All.Null);
            Assert.That(rows.Select(row => row["lookups"]), Is.All.EqualTo(0L));
        });
    }

    [Test, Category("AC5"), Category("AC22"), Category("TP-032")]
    public async Task Should_KeepInAppRowsOutOfEveryList_AndUnrevocableFromThem()
    {
        var ordinary = await AssistantAsync(World.Milo, World.Alpha);
        await OpenSessionAsync(World.Milo, World.Alpha);
        var inApp = (Guid)(await Rows.TokensAsync(World.Company, "IN_APP_ASSISTANT", Cancellation))[0]["id"]!;
        var milo = Ai.Assistants(await SessionAsync(World.Milo));

        var mine = await milo.ListAsync(Cancellation);
        var tokens = await Ai.ApiTokens(await SessionAsync(World.Ada)).ListAsync(Cancellation);
        var revokeInApp = await milo.RevokeRawAsync(inApp, Cancellation);
        var revokeOrdinary = await milo.RevokeRawAsync(ordinary.Assistant.Id, Cancellation);

        Expect(revokeInApp, HttpStatusCode.NotFound);
        Expect(revokeOrdinary, HttpStatusCode.NoContent);
        Assert.Multiple(() =>
        {
            Assert.That(mine.Select(a => a.Id), Is.EqualTo(new[] { ordinary.Assistant.Id }));
            Assert.That(JsonSerializer.Serialize(tokens), Does.Not.Contain(inApp.ToString("D")));
        });
    }

    [Test, Category("AC4"), Category("AC23"), Category("TP-033")]
    public async Task Should_Answer403_When_TheCredentialMintsAnotherToken()
    {
        var bot = (await OpenSessionAsync(World.Mara, null)).Token;

        var response = await Ai.Assistants(bot).ConnectRawAsync(new AssistantInput("second-bot", null), Cancellation);

        Expect(response, HttpStatusCode.Forbidden);
    }

    [Category("AC4"), Category("AC23"), Category("TP-034")]
    [TestCase("ci", HttpStatusCode.Forbidden)]
    [TestCase("assistant", HttpStatusCode.Forbidden)]
    [TestCase("anonymous", HttpStatusCode.Unauthorized)]
    public async Task Should_OpenASessionForASessionOnly(string caller, HttpStatusCode expected)
    {
        var token = caller switch
        {
            "ci" => await CiTokenAsync(World.Alpha),
            "assistant" => (await AssistantAsync(World.Mara, null)).Secret,
            _ => string.Empty,
        };

        var response = await Ai.Assist(token).OpenSessionRawAsync(null, Cancellation);

        Expect(response, expected);
    }

    [Test, Category("AC4"), Category("TP-035")]
    public async Task Should_Answer429_When_TheCredentialExceedsTheTokenLimit()
    {
        await using var limited = StartHost(SecretKey, AuthLimitsBinding.TokenRateLimitSettings);
        using var client = ApiClient.ForHost(limited);
        var session = limited.SessionFor(
            World.Mara, World.Company, await Identity.PermissionVersionAsync(World.Mara, Cancellation), Ids.NewId());
        var opened = await client.Assist(session).OpenSessionRawAsync(null, Cancellation);
        Expect(opened, HttpStatusCode.OK);
        var bot = ApiClient.Deserialize<AssistantCredential>(opened).Token;

        var answers = new List<HttpStatusCode>();
        foreach (var _ in Enumerable.Range(0, 6))
        {
            answers.Add((await client.Projects(bot).ListRawAsync(Cancellation)).StatusCode);
        }

        Assert.Multiple(() =>
        {
            Assert.That(answers[0], Is.EqualTo(HttpStatusCode.OK));
            Assert.That(answers, Does.Contain(HttpStatusCode.TooManyRequests));
        });
    }
}
