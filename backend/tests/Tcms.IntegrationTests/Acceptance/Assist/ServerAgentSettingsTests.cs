using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>AC8, AC9, AC17 and AC24 of <c>docs/specs/2026-12-20-connect-ai-design.md</c>: the server agent's settings, and AI off.</summary>
[TestFixture]
public sealed class ServerAgentSettingsTests : AssistTest
{
    // Made with the host and disposed with the test: its listeners are process-wide.
    private AssistCapture capture = null!;

    protected override void Customize(IWebHostBuilder builder)
    {
        // A second host of the same test shares the first one's capture.
        capture ??= new AssistCapture();
        Capture(builder, capture);
    }

    [TearDown]
    public void StopCapturing()
    {
        capture.Dispose();
        capture = null!;
    }

    [Test, Category("AC8"), Category("AC9"), Category("TP-001")]
    public async Task Should_SaveTheAgentAndShowOnlyTheKeyHint_When_AManagerSavesAFirstAgent()
    {
        var key = StagedKey();
        var session = await SessionAsync(World.Mara);

        var response = await Ai.ServerAgents(session).SaveRawAsync(World.Alpha, AgentBody(key), Cancellation);

        Expect(response, HttpStatusCode.OK);
        var saved = ApiClient.Deserialize<ServerAgent>(response);
        Assert.Multiple(() =>
        {
            Assert.That(saved.Configured, Is.True);
            Assert.That(saved.KeyHint, Is.EqualTo("WXYZ"));
            Assert.That(saved.TokensThisMonth, Is.Zero);
            Assert.That(saved.UpdatedAt, Is.EqualTo(Now));
            Assert.That(response.Content, Does.Not.Contain("apiKey"));
            Assert.That(response.Content, Does.Not.Contain(key));
        });
    }

    [Test, Category("AC8"), Category("AC9"), Category("TP-002")]
    public async Task Should_Answer400AndStoreNothing_When_TheFirstSaveHasNoKey()
    {
        var session = await SessionAsync(World.Mara);

        var response = await Ai.ServerAgents(session).SaveRawAsync(World.Alpha, AgentBody(null), Cancellation);

        Expect(response, HttpStatusCode.BadRequest);
        Assert.That(await Rows.AgentsOfAsync(World.Alpha, Cancellation), Is.Empty);
    }

    [Test, Category("AC8"), Category("AC9"), Category("TP-002")]
    public async Task Should_Answer400AndKeepTheAgent_When_TheProviderChangesWithoutAKey()
    {
        await SaveAgentAsync(World.Alpha);
        var session = await SessionAsync(World.Mara);

        var response = await Ai.ServerAgents(session).SaveRawAsync(
            World.Alpha, AgentBody(null, "openai", OpenAiModel), Cancellation);

        Expect(response, HttpStatusCode.BadRequest);
        var kept = await Ai.ServerAgents(session).GetAsync(World.Alpha, Cancellation);
        Assert.That(kept.Model, Is.EqualTo(Sonnet));
    }

    [Test, Category("AC8"), Category("AC9"), Category("TP-002")]
    public async Task Should_KeepTheKey_When_TheSameProviderIsSavedWithoutOne()
    {
        await SaveAgentAsync(World.Alpha);
        var before = (await Rows.AgentsOfAsync(World.Alpha, Cancellation))[0]["key_ciphertext"];
        var session = await SessionAsync(World.Mara);

        var response = await Ai.ServerAgents(session).SaveRawAsync(World.Alpha, AgentBody(null, model: Haiku), Cancellation);

        Expect(response, HttpStatusCode.OK);
        var after = (await Rows.AgentsOfAsync(World.Alpha, Cancellation))[0];
        Assert.Multiple(() =>
        {
            Assert.That(after["key_ciphertext"], Is.EqualTo(before));
            Assert.That(ApiClient.Deserialize<ServerAgent>(response).KeyHint, Is.EqualTo("WXYZ"));
        });
    }

    [Category("AC8"), Category("TP-003")]
    [TestCase("openai", Sonnet, HttpStatusCode.BadRequest)]
    [TestCase("openai", OpenAiModel, HttpStatusCode.OK)]
    public async Task Should_AcceptOnlyAListedModelOfTheProvider(string provider, string model, HttpStatusCode expected)
    {
        var session = await SessionAsync(World.Mara);

        var response = await Ai.ServerAgents(session).SaveRawAsync(
            World.Alpha, AgentBody(StagedKey(), provider, model), Cancellation);

        Expect(response, expected);
    }

    [Category("AC8"), Category("TP-004")]
    [TestCase(7, HttpStatusCode.BadRequest)]
    [TestCase(8, HttpStatusCode.OK)]
    [TestCase(500, HttpStatusCode.OK)]
    [TestCase(501, HttpStatusCode.BadRequest)]
    public async Task Should_BoundTheKeysLength(int length, HttpStatusCode expected)
    {
        var session = await SessionAsync(World.Mara);

        var response = await Ai.ServerAgents(session).SaveRawAsync(
            World.Alpha, AgentBody(new string('k', length)), Cancellation);

        Expect(response, expected);
    }

    [Category("AC8"), Category("AC15"), Category("TP-005")]
    [TestCase(999L, HttpStatusCode.BadRequest)]
    [TestCase(1_000L, HttpStatusCode.OK)]
    [TestCase(1_000_000_000L, HttpStatusCode.OK)]
    [TestCase(1_000_000_001L, HttpStatusCode.BadRequest)]
    public async Task Should_BoundTheMonthlyBudget(long budget, HttpStatusCode expected)
    {
        var session = await SessionAsync(World.Mara);

        var response = await Ai.ServerAgents(session).SaveRawAsync(
            World.Alpha, AgentBody(StagedKey(), budget: budget), Cancellation);

        Expect(response, expected);
    }

    [Test, Category("AC8"), Category("AC9"), Category("TP-006")]
    public async Task Should_HandTheStagedKeyToALaterClaim_When_TheAgentWasEditedWithoutOne()
    {
        var key = StagedKey();
        await SaveAgentAsync(World.Alpha, key);
        await SaveAgentAsync(World.Alpha, enabled: false, budget: 5_000, withKey: false);
        await SaveAgentAsync(World.Alpha, enabled: true, budget: 5_000, withKey: false);
        await JobAsync(World.Alpha);

        var claimed = await ClaimAsync();

        Assert.That(claimed.ApiKey, Is.EqualTo(key));
    }

    [Test, Category("AC8"), Category("AC9"), Category("TP-007")]
    public async Task Should_Answer403AndChangeNothing_When_AMemberWritesTheAgent()
    {
        await SaveAgentAsync(World.Alpha);
        var member = await SessionAsync(World.Milo);
        var agents = Ai.ServerAgents(member);

        var save = await agents.SaveRawAsync(World.Alpha, AgentBody(StagedKey(), enabled: false), Cancellation);
        var remove = await agents.RemoveRawAsync(World.Alpha, Cancellation);
        var check = await agents.CheckRawAsync(World.Alpha, Cancellation);

        Expect(save, HttpStatusCode.Forbidden);
        Expect(remove, HttpStatusCode.Forbidden);
        Expect(check, HttpStatusCode.Forbidden);
        var rows = await Rows.AgentsOfAsync(World.Alpha, Cancellation);
        Assert.That(rows.Select(row => row["enabled"]), Is.EqualTo(new object[] { true }));
    }

    // "A reader with no project:settings" (TP-007) is Milo: no person's role holds project:read without project:contribute.
    [Test, Category("AC8"), Category("AC9"), Category("TP-007")]
    public async Task Should_ShowAMemberWhetherItWorksButNoKeyHint()
    {
        await SaveAgentAsync(World.Alpha);

        var read = await Ai.ServerAgents(await SessionAsync(World.Milo)).GetAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.Configured, Is.True);
            Assert.That(read.Enabled, Is.True);
            Assert.That(read.KeyHint, Is.Null);
        });
    }

    // OQ1 assumption: provider, model and budget are not secret, so a Member sees them; only the hint is withheld.
    [Test, Category("AC8"), Category("AC17"), Category("TP-008")]
    public async Task Should_ShowAMemberTheRefusalButNeverTheHint()
    {
        await SaveAgentAsync(World.Alpha);
        await Seed.ServerAgentRefusedAsync(World.Company, World.Alpha, Now, Cancellation);

        var read = await Ai.ServerAgents(await SessionAsync(World.Milo)).GetAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.KeyRefusedCode, Is.EqualTo("byo_key_rejected"));
            Assert.That(read.KeyHint, Is.Null);
            Assert.That(read.Model, Is.EqualTo(Sonnet));
            Assert.That(read.MonthlyTokenBudget, Is.EqualTo(2_000_000));
        });
    }

    [Category("AC4"), Category("AC8"), Category("TP-009")]
    [TestCase("assistant")]
    [TestCase("ci")]
    [TestCase("in-app")]
    public async Task Should_Answer403_When_ACredentialChangesTheSettings(string credential)
    {
        var token = credential switch
        {
            "assistant" => (await AssistantAsync(World.Mara, World.Alpha)).Secret,
            "ci" => await CiTokenAsync(World.Alpha),
            _ => (await OpenSessionAsync(World.Mara, World.Alpha)).Token,
        };
        var agents = Ai.ServerAgents(token);

        var save = await agents.SaveRawAsync(World.Alpha, AgentBody(StagedKey()), Cancellation);
        var check = await agents.CheckRawAsync(World.Alpha, Cancellation);

        Expect(save, HttpStatusCode.Forbidden);
        Expect(check, HttpStatusCode.Forbidden);
    }

    // OQ2 assumption: removing when none is set up is 204 too (the contract says so).
    [Test, Category("AC8"), Category("AC9"), Category("TP-010")]
    public async Task Should_RemoveTheSettingsKeyAndTokenRow_When_AManagerRemovesTheAgent()
    {
        await AgentCredentialAsync();
        var waiting = await JobAsync(World.Alpha);
        var agents = Ai.ServerAgents(await SessionAsync(World.Mara));

        var first = await agents.RemoveRawAsync(World.Alpha, Cancellation);
        var second = await agents.RemoveRawAsync(World.Alpha, Cancellation);

        Expect(first, HttpStatusCode.NoContent);
        Expect(second, HttpStatusCode.NoContent);
        var read = await agents.GetAsync(World.Alpha, Cancellation);
        var tokens = await Rows.TokensAsync(World.Company, "SERVER_AGENT", Cancellation);
        var job = await ReadJobAsync(World.Alpha, waiting);
        Assert.Multiple(() =>
        {
            Assert.That(read.Configured, Is.False);
            Assert.That(tokens.Select(row => row["revoked_at"]), Has.None.Null);
            Assert.That(tokens, Is.Not.Empty);
            Assert.That(job.State, Is.EqualTo(AiJobState.WAITING));
            Assert.That(job.WaitingReason, Is.EqualTo(AiJobWaitingReason.NO_SERVER_AGENT));
        });
        Assert.That(await Rows.AgentsOfAsync(World.Alpha, Cancellation), Is.Empty);
    }

    [Test, Category("AC8"), Category("TP-011")]
    public async Task Should_NeedANewKeyAndKeepOneLiveTokenRow_When_SetUpAgainAfterARemove()
    {
        await SaveAgentAsync(World.Alpha);
        await Seed.ServerAgentRefusedAsync(World.Company, World.Alpha, Now, Cancellation);
        var agents = Ai.ServerAgents(await SessionAsync(World.Mara));
        Expect(await agents.RemoveRawAsync(World.Alpha, Cancellation), HttpStatusCode.NoContent);

        var withoutKey = await agents.SaveRawAsync(World.Alpha, AgentBody(null), Cancellation);
        var again = await SaveAgentAsync(World.Alpha);

        Expect(withoutKey, HttpStatusCode.BadRequest);
        var tokens = await Rows.TokensAsync(World.Company, "SERVER_AGENT", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(again.KeyRefusedCode, Is.Null);
            Assert.That(tokens.Count(row => row["revoked_at"] is null), Is.EqualTo(1));
        });
    }

    [Test, Category("AC9"), Category("TP-012")]
    public async Task Should_ServeTheKeyNowhere_When_AKeyHasBeenSaved()
    {
        var key = StagedKey("SWEEP");
        await SaveAgentAsync(World.Alpha, key);
        var mara = await SessionAsync(World.Mara);
        var check = await Ai.ServerAgents(mara).CheckRawAsync(World.Alpha, Cancellation);
        Expect(check, HttpStatusCode.Accepted);
        var jobId = ApiClient.Deserialize<AiJob>(check).Id;
        var ada = await SessionAsync(World.Ada);

        RestResponse[] bodies =
        [
            await Ai.ServerAgents(mara).GetRawAsync(World.Alpha, Cancellation),
            await Ai.AiJobs(mara).ListRawAsync(World.Alpha, Cancellation),
            await Ai.AiJobs(mara).GetRawAsync(World.Alpha, jobId, Cancellation),
            await Ai.AuditEvents(ada).CompanyTrailRawAsync(AuditTrailQuery.None, Cancellation),
            await Ai.AuditEvents(mara).ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation),
        ];
        var audits = await Rows.AuditTextsAsync(World.Company, Cancellation);
        using var runner = new OperatorVerbRunner(Suite.Postgres);
        var archive = await new ExportFlow(new OperatorVerbFlow(runner), runner, Seed, Ids)
            .ExportedAsync($"seed-{World.Company:N}", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(bodies.Select(body => body.StatusCode), Is.All.EqualTo(HttpStatusCode.OK));
            Assert.That(bodies.Select(body => body.Content), Has.None.Contains(key));
            Assert.That(audits, Has.None.Contains(key));
            Assert.That(archive.RowsOf("server_agent"), Is.EqualTo(1), "the sweep must cover the agent's row");
            Assert.That(archive.EntriesCarrying([key]), Is.Empty);
        });
    }

    [Test, Category("AC9"), Category("TP-013")]
    public async Task Should_StoreTheKeyOnlyEncryptedUnderTheHostsKey()
    {
        var key = StagedKey("REST");
        await SaveAgentAsync(World.Alpha, key);
        var first = (byte[])(await Rows.AgentsOfAsync(World.Alpha, Cancellation))[0]["key_ciphertext"]!;
        await SaveAgentAsync(World.Alpha, key);

        var stored = (await Rows.AgentsOfAsync(World.Alpha, Cancellation))[0];

        var cipher = (byte[])stored["key_ciphertext"]!;
        Assert.Multiple(() =>
        {
            Assert.That(Encoding.UTF8.GetString(cipher), Does.Not.Contain(key));
            Assert.That(stored["key_hint"], Is.EqualTo("WXYZ"));
            Assert.That(Open(SecretKey, cipher), Is.EqualTo(key));
            Assert.That(() => Open(NewSecretKey(), cipher), Throws.InstanceOf<CryptographicException>());
            Assert.That(cipher, Is.Not.EqualTo(first));
        });
    }

    [Test, Category("AC9"), Category("TP-014")]
    public async Task Should_PutTheKeyInNoLogLineAndNoSpan_When_SavedCheckedAndClaimed()
    {
        var key = StagedKey("LOG");
        await SaveAgentAsync(World.Alpha, key);
        var check = await Ai.ServerAgents(await SessionAsync(World.Mara)).CheckRawAsync(World.Alpha, Cancellation);
        Expect(check, HttpStatusCode.Accepted);

        var claimed = await ClaimAsync();

        Assert.Multiple(() =>
        {
            Assert.That(claimed.ApiKey, Is.EqualTo(key));
            Assert.That(capture.SpansOf(Ai.TraceId), Is.Not.Empty);
            Assert.That(capture.Lines, Has.None.Contains(key));
            Assert.That(capture.SpanTextsOf(Ai.TraceId), Has.None.Contains(key));
        });
    }

    // OQ12: the action names are B2's to choose, so this asserts a new audit row by the Manager, naming the project, and no key.
    [Test, Category("AC5"), Category("AC8"), Category("AC9"), Category("TP-015")]
    public async Task Should_AuditTheSaveAndTheRemoveUnderTheManagerWithoutTheKey()
    {
        var key = StagedKey("AUDIT");
        const string ByMara =
            "SELECT count(*) FROM audit_event WHERE company_id = @company AND actor_user_id = @actor AND project_id = @project";
        (string, object)[] filter = [("company", World.Company), ("actor", World.Mara), ("project", World.Alpha)];

        await SaveAgentAsync(World.Alpha, key);
        var saved = await Rows.CountAsync(ByMara, Cancellation, filter);
        Expect(
            await Ai.ServerAgents(await SessionAsync(World.Mara)).RemoveRawAsync(World.Alpha, Cancellation),
            HttpStatusCode.NoContent);
        var removed = await Rows.CountAsync(ByMara, Cancellation, filter);

        var audits = await Rows.AuditTextsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.GreaterThanOrEqualTo(1));
            Assert.That(removed, Is.GreaterThan(saved));
            Assert.That(audits, Has.None.Contains(key));
        });
    }

    [Test, Category("AC17"), Category("TP-016")]
    public async Task Should_ClearTheRefusalOnlyWithANewKey()
    {
        await SaveAgentAsync(World.Alpha);
        await JobAsync(World.Alpha);
        var claimed = await ClaimAsync();
        await ReportAsync(claimed.LeaseId, Result("KEY_REFUSED", errorCode: "byo_key_rejected"));
        var agents = Ai.ServerAgents(await SessionAsync(World.Mara));

        var refused = await agents.GetAsync(World.Alpha, Cancellation);
        var budgetOnly = await SaveAgentAsync(World.Alpha, budget: 5_000, withKey: false);
        var newKey = await SaveAgentAsync(World.Alpha, StagedKey("NEW"), budget: 5_000);

        Assert.Multiple(() =>
        {
            Assert.That(refused.KeyRefusedCode, Is.EqualTo("byo_key_rejected"));
            Assert.That(refused.Enabled, Is.True);
            Assert.That(budgetOnly.KeyRefusedCode, Is.EqualTo("byo_key_rejected"));
            Assert.That(newKey.KeyRefusedCode, Is.Null);
        });
    }

    [Test, Category("AC8"), Category("AC12"), Category("TP-017")]
    public async Task Should_HoldJobsWhileSwitchedOffAndRunThemWhenSwitchedOn()
    {
        await SaveAgentAsync(World.Alpha, enabled: false);
        var jobId = await JobAsync(World.Alpha);

        var held = await ReadJobAsync(World.Alpha, jobId);
        var nothing = await GatewayClaimRawAsync();
        await SaveAgentAsync(World.Alpha, enabled: true, withKey: false);
        var queued = await ReadJobAsync(World.Alpha, jobId);
        var claimed = await ClaimAsync();

        Expect(nothing, HttpStatusCode.NoContent);
        Assert.Multiple(() =>
        {
            Assert.That(held.WaitingReason, Is.EqualTo(AiJobWaitingReason.SERVER_AGENT_OFF));
            Assert.That(queued.State, Is.EqualTo(AiJobState.QUEUED));
            Assert.That(claimed.JobId, Is.EqualTo(jobId));
        });
    }

    [Category("AC7"), Category("AC8"), Category("TP-018")]
    [TestCase("other project")]
    [TestCase("other company")]
    public async Task Should_Answer404_When_AManagerFromElsewhereReachesTheAgent(string from)
    {
        await SaveAgentAsync(World.Alpha);
        var session = from == "other project"
            ? await SessionAsync(World.Bella)
            : await SessionAsync(World.Otto, World.Umbra);
        var agents = Ai.ServerAgents(session);

        var read = await agents.GetRawAsync(World.Alpha, Cancellation);
        var write = await agents.SaveRawAsync(World.Alpha, AgentBody(StagedKey(), enabled: false), Cancellation);

        Expect(read, HttpStatusCode.NotFound);
        Expect(write, HttpStatusCode.NotFound);
        var rows = await Rows.AgentsOfAsync(World.Alpha, Cancellation);
        Assert.That(rows.Select(row => row["enabled"]), Is.EqualTo(new object[] { true }));
    }

    // OQ3 assumption: PUT carries no version, so the last write wins and neither save answers 500.
    [Category("AC8"), Category("TP-019")]
    [TestCase(false)]
    [TestCase(true)]
    public async Task Should_KeepOneAgentAndAnswerNo500_When_TwoManagersSaveAtOnce(bool exists)
    {
        if (exists)
        {
            await SaveAgentAsync(World.Alpha);
        }

        var mara = Ai.ServerAgents(await SessionAsync(World.Mara));
        var max = Ai.ServerAgents(await SessionAsync(World.Max));

        var answers = await Task.WhenAll(
            mara.SaveRawAsync(World.Alpha, AgentBody(StagedKey()), Cancellation),
            max.SaveRawAsync(World.Alpha, AgentBody(StagedKey()), Cancellation));

        Assert.That(answers.Select(answer => answer.StatusCode), Is.All.EqualTo(HttpStatusCode.OK));
        Assert.That(await Rows.AgentsOfAsync(World.Alpha, Cancellation), Has.Count.EqualTo(1));
    }

    // ---- AI off: Api is the run's host, which has no Tcms:Assist setting at all ----

    [Category("AC24"), Category("TP-106")]
    [TestCase("GET", "/projects/{p}/server-agent")]
    [TestCase("PUT", "/projects/{p}/server-agent")]
    [TestCase("DELETE", "/projects/{p}/server-agent")]
    [TestCase("POST", "/projects/{p}/server-agent/check")]
    [TestCase("GET", "/projects/{p}/ai-jobs")]
    [TestCase("GET", "/projects/{p}/ai-jobs/{x}")]
    [TestCase("POST", "/projects/{p}/ai-jobs/{x}/cancel")]
    [TestCase("POST", "/projects/{p}/ai-jobs/{x}/retry")]
    [TestCase("POST", "/projects/{p}/ai-jobs/{x}/claim")]
    [TestCase("POST", "/assist/sessions")]
    [TestCase("GET", "/me/assistants/current")]
    [TestCase("DELETE", "/me/assistants/current")]
    [TestCase("GET", "/assist/gateway/models")]
    [TestCase("POST", "/assist/gateway/jobs/claim")]
    [TestCase("POST", "/assist/gateway/leases/{x}/result")]
    public async Task Should_Answer404WithNoBody_When_AiIsOff(string method, string path)
    {
        var session = await IssuedSessionAsync(World.Mara, World.Company);
        var url = "/api/v1" + path.Replace("{p}", World.Alpha.ToString("D"), StringComparison.Ordinal)
            .Replace("{x}", Ids.NewId().ToString("D"), StringComparison.Ordinal);
        var response = await Api.Operations(session).SendJsonRawAsync(
            Enum.Parse<Method>(method, ignoreCase: true), url, "{}", Cancellation);

        Expect(response, HttpStatusCode.NotFound);
        Assert.That(response.Content, Is.Null.Or.Empty);
    }

    [Test, Category("AC24"), Category("TP-106")]
    public async Task Should_SayAiIsOffAndOfferNoModels_When_AiIsOff()
    {
        var status = await Api.Assist(await IssuedSessionAsync(World.Mara, World.Company)).StatusAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(status.Enabled, Is.False);
            Assert.That(status.Models, Is.Empty);
        });
    }

    [Test, Category("AC24"), Category("TP-107")]
    public async Task Should_KeepTheRestOfTheProductWorking_When_AiIsOff()
    {
        var mara = await IssuedSessionAsync(World.Mara, World.Company);
        var story = await Api.Issues(mara).TypeIdAsync(World.Alpha, "Story", Cancellation);

        var issue = await Api.Issues(mara).CreateAsync(IssueBodies.New(World.Alpha, story, "AI off"), Cancellation);
        var comment = await Api.Issues(mara).CommentRawAsync(issue.Key, "Still works", Cancellation);
        var projects = await Api.Projects(mara).ListAsync(Cancellation);
        var bot = await Api.Assistants(mara).ConnectAsync(
            new AssistantInput("off-bot", World.Alpha), HttpStatusCode.Created, Cancellation);
        var listed = await Api.Assistants(mara).ListAsync(Cancellation);
        var revoked = await Api.Assistants(mara).RevokeRawAsync(bot.Assistant.Id, Cancellation);

        Expect(comment, HttpStatusCode.Created);
        Expect(revoked, HttpStatusCode.NoContent);
        Assert.Multiple(() =>
        {
            Assert.That(projects.Select(project => project.Id), Does.Contain(World.Alpha));
            Assert.That(listed.Select(assistant => assistant.Id), Does.Contain(bot.Assistant.Id));
        });
    }

    [Test, Category("AC1"), Category("AC24"), Category("TP-108")]
    public async Task Should_ListTheConfiguredModelsInOrder_When_AiIsOn()
    {
        var status = await Ai.Assist(await SessionAsync(World.Milo)).StatusAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(status.Enabled, Is.True);
            Assert.That(
                status.Models.Take(4).Select(model => model.Id), Is.EqualTo(new[] { Sonnet, Haiku, OpenAiModel, GoogleModel }));
            Assert.That(status.Models.Select(model => model.Label), Has.All.Not.Empty);
            Assert.That(status.Models[0].Provider, Is.EqualTo(AssistModelProvider.Anthropic));
        });
    }

    /// <summary>AES-256-GCM as <c>SecretCipher</c> writes it: a 12-byte nonce, the ciphertext, a 16-byte tag.</summary>
    private static string Open(string base64Key, byte[] sealedBytes)
    {
        var clear = new byte[sealedBytes.Length - 28];
        using var aes = new AesGcm(Convert.FromBase64String(base64Key), 16);
        aes.Decrypt(sealedBytes.AsSpan(0, 12), sealedBytes.AsSpan(12, clear.Length), sealedBytes.AsSpan(sealedBytes.Length - 16), clear);
        return Encoding.UTF8.GetString(clear);
    }
}
