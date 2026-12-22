using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>AC10, AC13 and AC14: the check, the gateway's claim and a person's claim.</summary>
[TestFixture]
public sealed class AiJobClaimTests : AssistTest
{
    // OQ7 assumption: a second check while one is open answers 202 with the same job.
    [Test, Category("AC10"), Category("TP-066")]
    public async Task Should_EnqueueOneQueuedCheck_When_AManagerChecksTwice()
    {
        await SaveAgentAsync(World.Alpha);
        var agents = Ai.ServerAgents(await SessionAsync(World.Mara));

        var first = await agents.CheckRawAsync(World.Alpha, Cancellation);
        var second = await agents.CheckRawAsync(World.Alpha, Cancellation);

        Expect(first, HttpStatusCode.Accepted);
        Expect(second, HttpStatusCode.Accepted);
        var job = ApiClient.Deserialize<AiJob>(first);
        var row = await Rows.JobAsync(job.Id, Cancellation);
        var count = await Rows.CountAsync("SELECT count(*) FROM ai_job", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(job.Kind, Is.EqualTo("agent.check"));
            Assert.That(job.State, Is.EqualTo(AiJobState.QUEUED));
            Assert.That(job.RequestedBy?.Id, Is.EqualTo(World.Mara));
            Assert.That(row["unattended"], Is.True);
            Assert.That(ApiClient.Deserialize<AiJob>(second).Id, Is.EqualTo(job.Id));
            Assert.That(count, Is.EqualTo(1));
        });
    }

    [Test, Category("AC8"), Category("AC10"), Category("TP-067")]
    public async Task Should_Answer409_403Or404_When_TheCheckCannotStart()
    {
        var mara = Ai.ServerAgents(await SessionAsync(World.Mara));
        var milo = Ai.ServerAgents(await SessionAsync(World.Milo));

        var notConfigured = await mara.CheckRawAsync(World.Alpha, Cancellation);
        var member = await milo.CheckRawAsync(World.Alpha, Cancellation);
        var off = await Api.ServerAgents(await IssuedSessionAsync(World.Mara, World.Company))
            .CheckRawAsync(World.Alpha, Cancellation);

        Expect(notConfigured, HttpStatusCode.Conflict);
        Expect(member, HttpStatusCode.Forbidden);
        Expect(off, HttpStatusCode.NotFound);
        Assert.That(ApiClient.Deserialize<Problem>(notConfigured).Type, Is.EqualTo("server-agent-not-configured"));
    }

    [Test, Category("AC10"), Category("AC11"), Category("AC16"), Category("TP-068")]
    public async Task Should_HandOverTheChecksInstructionsToolAndLimits()
    {
        await SaveAgentAsync(World.Alpha);
        Expect(
            await Ai.ServerAgents(await SessionAsync(World.Mara)).CheckRawAsync(World.Alpha, Cancellation),
            HttpStatusCode.Accepted);

        var run = await ClaimAsync();

        Assert.Multiple(() =>
        {
            Assert.That(run.Tools, Is.EqualTo(new[] { "tcms_whoami" }));
            Assert.That(run.Instructions, Does.Contain("Alpha Payments"));
            Assert.That(run.MaxSteps, Is.EqualTo(30));
            Assert.That(run.MaxTokens, Is.EqualTo(200_000));
            Assert.That(run.Deadline, Is.EqualTo(Now.AddMinutes(10)));
        });
    }

    [Test, Category("AC10"), Category("AC14"), Category("TP-069")]
    public async Task Should_HandTheGatewayTheKeyAndALease_When_ItClaims()
    {
        var key = StagedKey();
        await SaveAgentAsync(World.Alpha, key);
        var jobId = await JobAsync(World.Alpha);

        var run = await ClaimAsync();

        var row = await Rows.JobAsync(jobId, Cancellation);
        var leases = await Rows.LeasesOfAsync(jobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(run.JobId, Is.EqualTo(jobId));
            Assert.That(run.LeaseId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(run.Provider, Is.EqualTo(AiJobClaimedProvider.Anthropic));
            Assert.That(run.Model, Is.EqualTo(Sonnet));
            Assert.That(run.ApiKey, Is.EqualTo(key));
            Assert.That(Segment(run.Credential.Token, 0).GetProperty("typ").GetString(), Is.EqualTo("at+assist"));
            Assert.That(run.Credential.ExpiresAt, Is.EqualTo(Now.AddMinutes(15)).Within(TimeSpan.FromSeconds(1)));
            Assert.That(row["status"], Is.EqualTo("RUNNING"));
            Assert.That(row["payer"], Is.EqualTo("SERVER_AGENT"));
            Assert.That(row["attempts"], Is.EqualTo(1));
            Assert.That(row["lease_until"], Is.EqualTo(Now.AddMinutes(15).UtcDateTime));
            Assert.That(leases, Is.EqualTo(1));
        });
    }

    // OQ20 assumption: a wrong or missing secret is 401 with no detail.
    [Category("AC14"), Category("TP-070")]
    [TestCase("none")]
    [TestCase("wrong")]
    [TestCase("one short")]
    [TestCase("session")]
    [TestCase("assistant")]
    [TestCase("ci")]
    public async Task Should_Answer401AndClaimNothing_When_TheCallerIsNotTheGateway(string caller)
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);
        var bearer = caller switch
        {
            "none" => string.Empty,
            "wrong" => new string('w', GatewaySecret.Length),
            "one short" => GatewaySecret[..^1],
            "session" => await SessionAsync(World.Mara),
            "assistant" => (await AssistantAsync(World.Mara, null)).Secret,
            _ => await CiTokenAsync(World.Alpha),
        };

        var claim = await Ai.Gateway(bearer).ClaimRawAsync(Cancellation);
        var models = await Ai.Gateway(bearer).ModelsRawAsync(Cancellation);

        Expect(claim, HttpStatusCode.Unauthorized);
        Expect(models, HttpStatusCode.Unauthorized);
        Assert.That((await Rows.JobAsync(jobId, Cancellation))["status"], Is.EqualTo("PENDING"));
    }

    [Test, Category("AC14"), Category("TP-070")]
    public async Task Should_OpenNoOtherRoute_When_TheSecretIsOfferedAsABearer()
    {
        var response = await Ai.Projects(GatewaySecret).ListRawAsync(Cancellation);
        var models = await Ai.Gateway(GatewaySecret).ModelsRawAsync(Cancellation);

        Expect(response, HttpStatusCode.Unauthorized);
        Expect(models, HttpStatusCode.OK);
    }

    [Category("AC12"), Category("AC14"), Category("TP-071")]
    [TestCase("no job")]
    [TestCase("not unattended")]
    [TestCase("off")]
    [TestCase("refused")]
    [TestCase("budget spent")]
    [TestCase("no agent")]
    [TestCase("retry not due")]
    public async Task Should_Answer204_When_NothingMayRun(string cause)
    {
        if (cause != "no agent")
        {
            await SaveAgentAsync(World.Alpha, enabled: cause != "off", budget: 1_000);
        }

        if (cause == "refused")
        {
            await Seed.ServerAgentRefusedAsync(World.Company, World.Alpha, Now, Cancellation);
        }

        if (cause == "budget spent")
        {
            await SpentAsync(World.Alpha, 1_000);
        }

        if (cause != "no job")
        {
            await JobAsync(World.Alpha, Due() with
            {
                Unattended = cause != "not unattended",
                NextAttemptAt = cause == "retry not due" ? Now.AddMinutes(1) : Now.AddMinutes(-1),
            });
        }

        var response = await GatewayClaimRawAsync();

        Expect(response, HttpStatusCode.NoContent);
    }

    [Test, Category("AC14"), Category("AC15"), Category("TP-072")]
    public async Task Should_ClaimTheOldestEligibleJob_SkippingASpentProject()
    {
        await SaveAgentAsync(World.Alpha);
        await SaveAgentAsync(World.Beta, budget: 1_000);
        await SpentAsync(World.Beta, 1_000);
        await JobAsync(World.Beta, Due() with { NextAttemptAt = Now.AddHours(-3), CreatedAt = Now.AddHours(-3) });
        var older = await JobAsync(World.Alpha, Due() with { NextAttemptAt = Now.AddHours(-2), CreatedAt = Now.AddHours(-2) });
        await JobAsync(World.Alpha);

        var run = await ClaimAsync();

        Assert.That(run.JobId, Is.EqualTo(older));
    }

    [Test, Category("AC14"), Category("TP-073")]
    public async Task Should_GiveTheJobToExactlyOne_When_EightGatewayClaimsRace()
    {
        await SaveAgentAsync(World.Alpha);
        await JobAsync(World.Alpha);

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => GatewayClaimRawAsync()));

        Assert.Multiple(() =>
        {
            Assert.That(answers.Count(a => a.StatusCode == HttpStatusCode.OK), Is.EqualTo(1));
            Assert.That(answers.Count(a => a.StatusCode == HttpStatusCode.NoContent), Is.EqualTo(7));
        });
    }

    [Test, Category("AC14"), Category("TP-073")]
    public async Task Should_GiveTheJobToExactlyOne_When_TwoPeopleRace()
    {
        var jobId = await JobAsync(World.Alpha, Due() with { Unattended = false });
        var milo = Ai.AiJobs(await SessionAsync(World.Milo));
        var bo = Ai.AiJobs(await SessionAsync(World.Bo));

        var answers = await Task.WhenAll(
            milo.ClaimRawAsync(World.Alpha, jobId, Cancellation), bo.ClaimRawAsync(World.Alpha, jobId, Cancellation));

        Assert.That(
            answers.Select(a => a.StatusCode), Is.EquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
    }

    [Test, Category("AC14"), Category("TP-073")]
    public async Task Should_GiveTheJobToExactlyOne_When_APersonRacesTheGateway()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);
        var milo = Ai.AiJobs(await SessionAsync(World.Milo));

        var person = milo.ClaimRawAsync(World.Alpha, jobId, Cancellation);
        var gateway = GatewayClaimRawAsync();
        await Task.WhenAll(person, gateway);

        var won = new[] { (await person).StatusCode, (await gateway).StatusCode }.Count(s => s == HttpStatusCode.OK);
        var lost = (await person).StatusCode == HttpStatusCode.OK
            ? (await gateway).StatusCode == HttpStatusCode.NoContent
            : (await person).StatusCode == HttpStatusCode.Conflict;
        Assert.Multiple(() =>
        {
            Assert.That(won, Is.EqualTo(1));
            Assert.That(lost, Is.True);
        });
    }

    [Test, Category("AC13"), Category("TP-074")]
    public async Task Should_RunOnTheCallersOwnCredentialWithoutAKey_When_APersonClaims()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);

        var response = await Ai.AiJobs(await SessionAsync(World.Milo)).ClaimRawAsync(World.Alpha, jobId, Cancellation);

        Expect(response, HttpStatusCode.OK);
        var run = ApiClient.Deserialize<AiJobRun>(response);
        var projects = await Ai.Projects(run.Credential.Token).ListAsync(Cancellation);
        var me = await Ai.Me(run.Credential.Token).GetAsync(HttpStatusCode.OK, Cancellation);
        var row = await Rows.JobAsync(jobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.Content, Does.Not.Contain("apiKey"));
            Assert.That(me.Id, Is.EqualTo(World.Milo));
            Assert.That(projects.Select(p => p.Id), Is.EqualTo(new[] { World.Alpha }));
            Assert.That(row["status"], Is.EqualTo("RUNNING"));
            Assert.That(row["payer"], Is.EqualTo("PERSON"));
            Assert.That(row["paid_by"], Is.EqualTo(World.Milo));
        });
    }

    [Category("AC13"), Category("AC23"), Category("TP-075")]
    [TestCase("no grant", HttpStatusCode.NotFound)]
    [TestCase("assistant token", HttpStatusCode.Forbidden)]
    [TestCase("assistant credential", HttpStatusCode.Forbidden)]
    [TestCase("ci", HttpStatusCode.Forbidden)]
    [TestCase("server agent", HttpStatusCode.Forbidden)]
    public async Task Should_RefuseTheClaimAndLeaveTheJobPending(string caller, HttpStatusCode expected)
    {
        var token = caller switch
        {
            "no grant" => await SessionAsync(World.Nina),
            "assistant token" => (await AssistantAsync(World.Milo, World.Alpha)).Secret,
            "assistant credential" => (await OpenSessionAsync(World.Milo, World.Alpha)).Token,
            "ci" => await CiTokenAsync(World.Alpha),
            _ => await AgentCredentialAsync(),
        };
        var jobId = await JobAsync(World.Alpha, Due() with { Unattended = false });

        var response = await Ai.AiJobs(token).ClaimRawAsync(World.Alpha, jobId, Cancellation);

        Expect(response, expected);
        Assert.That((await Rows.JobAsync(jobId, Cancellation))["status"], Is.EqualTo("PENDING"));
    }

    [Category("AC13"), Category("AC14"), Category("TP-076")]
    [TestCase("waiting", HttpStatusCode.OK)]
    [TestCase("queued", HttpStatusCode.OK)]
    [TestCase("RUNNING", HttpStatusCode.Conflict)]
    [TestCase("DONE", HttpStatusCode.Conflict)]
    [TestCase("FAILED", HttpStatusCode.Conflict)]
    [TestCase("CANCELLED", HttpStatusCode.Conflict)]
    public async Task Should_LetAPersonClaimOnlyAPendingJob(string state, HttpStatusCode expected)
    {
        if (state == "queued")
        {
            await SaveAgentAsync(World.Alpha);
        }

        var jobId = await JobAsync(World.Alpha, state is "waiting" or "queued"
            ? Due()
            : Due() with { Status = state, LeaseUntil = Now.AddMinutes(10) });

        var response = await Ai.AiJobs(await SessionAsync(World.Milo)).ClaimRawAsync(World.Alpha, jobId, Cancellation);

        Expect(response, expected);
    }

    [Test, Category("AC13"), Category("AC15"), Category("TP-077")]
    public async Task Should_NotAlsoRunItNorCountItsTokens_When_APersonClaimed()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);
        var response = await Ai.AiJobs(await SessionAsync(World.Milo)).ClaimRawAsync(World.Alpha, jobId, Cancellation);
        Expect(response, HttpStatusCode.OK);
        var lease = ApiClient.Deserialize<AiJobRun>(response).LeaseId;

        var gateway = await GatewayClaimRawAsync();
        await ReportAsync(lease, Result("DONE", 5_000, 500));
        var agent = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);

        Expect(gateway, HttpStatusCode.NoContent);
        Assert.That(agent.TokensThisMonth, Is.Zero);
    }

    [Test, Category("AC14"), Category("TP-078")]
    public async Task Should_BecomeClaimableAtFifteenMinutes_When_ARunIsAbandoned()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);
        var first = await ClaimAsync();

        Host.Time.Advance(TimeSpan.FromSeconds(899));
        var early = await GatewayClaimRawAsync();
        Host.Time.Advance(TimeSpan.FromSeconds(1));
        var second = await ClaimAsync();
        var stale = await ReportRawAsync(first.LeaseId, Result("DONE"));

        Expect(early, HttpStatusCode.NoContent);
        Expect(stale, HttpStatusCode.NotFound);
        var row = await Rows.JobAsync(jobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(second.JobId, Is.EqualTo(jobId));
            Assert.That(second.LeaseId, Is.Not.EqualTo(first.LeaseId));
            Assert.That(row["attempts"], Is.EqualTo(2));
        });
    }

    // OQ8 assumption: an expired lease counts as a failed attempt, so the third ends the job FAILED with lease-expired.
    [Test, Category("AC14"), Category("AC18"), Category("TP-079")]
    public async Task Should_FailTheJob_When_ItIsAbandonedThreeTimes()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);
        foreach (var _ in Enumerable.Range(0, 3))
        {
            await ClaimAsync();
            Host.Time.Advance(TimeSpan.FromMinutes(15));
        }

        var fourth = await GatewayClaimRawAsync();

        Expect(fourth, HttpStatusCode.NoContent);
        var job = await ReadJobAsync(World.Alpha, jobId);
        Assert.Multiple(() =>
        {
            Assert.That(job.State, Is.EqualTo(AiJobState.FAILED));
            Assert.That(job.ErrorCode, Is.EqualTo("lease-expired"));
        });
    }

    [Test, Category("AC13"), Category("AC20"), Category("TP-080")]
    public async Task Should_TakeItsPayerAnew_When_AnAbandonedPersonRunIsReclaimedByTheGateway()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);
        Expect(
            await Ai.AiJobs(await SessionAsync(World.Milo)).ClaimRawAsync(World.Alpha, jobId, Cancellation),
            HttpStatusCode.OK);

        Host.Time.Advance(TimeSpan.FromMinutes(15));
        await ClaimAsync();

        var job = await ReadJobAsync(World.Alpha, jobId);
        Assert.Multiple(() =>
        {
            Assert.That(job.Payer, Is.EqualTo(AiJobPayer.SERVER_AGENT));
            Assert.That(job.PaidBy, Is.Null);
        });
    }

    [Test, Category("AC14"), Category("TP-081")]
    public async Task Should_ClaimEachSmallCompaniesJobWithinThree_When_OneCompanyHasFifty()
    {
        var third = await Seed.TrackerCompanyAsync(Cancellation);
        var thirdProject = await Seed.TrackerProjectAsync(third, "THR", "Third", Cancellation);
        var thirdManager = await Seed.TrackerMemberAsync(third, "Tess", RoleIds.Manager, [thirdProject], Cancellation);
        await SaveAgentAsync(World.Alpha);
        await SaveAgentAsync(World.UmbraProject);
        var saved = await Ai.ServerAgents(await SessionAsync(thirdManager, third)).SaveRawAsync(
            thirdProject, AgentBody(StagedKey()), Cancellation);
        Expect(saved, HttpStatusCode.OK);
        foreach (var _ in Enumerable.Range(0, 50))
        {
            await JobAsync(World.Alpha, Due() with { NextAttemptAt = Now.AddHours(-1), CreatedAt = Now.AddHours(-1) });
        }

        var single = await JobAsync(World.UmbraProject);
        var other = await JobAsync(thirdProject, companyId: third);

        var claimed = new[] { (await ClaimAsync()).JobId, (await ClaimAsync()).JobId, (await ClaimAsync()).JobId };

        Assert.That(claimed, Does.Contain(single).And.Contain(other));
    }

    [Test, Category("AC7"), Category("TP-082")]
    public async Task Should_HandOverOnlyTheClaimedCompanysKey()
    {
        var acme = StagedKey("ACME");
        var umbra = StagedKey("UMBRA");
        await SaveAgentAsync(World.Alpha, acme);
        await SaveAgentAsync(World.UmbraProject, umbra);
        var umbraJob = await JobAsync(World.UmbraProject);

        var run = await ClaimAsync();

        var leases = await Rows.RowsAsync(
            "SELECT company_id FROM ai_job_lease WHERE lease_id = @lease", Cancellation, ("lease", run.LeaseId));
        Assert.Multiple(() =>
        {
            Assert.That(run.JobId, Is.EqualTo(umbraJob));
            Assert.That(run.ApiKey, Is.EqualTo(umbra));
            Assert.That(leases.Select(row => row["company_id"]), Is.EqualTo(new object[] { World.Umbra }));
        });
    }

    // OQ9 assumption: a key that can no longer be opened is no 500 and no loop; the agent reads as refused.
    [Test, Category("AC9"), Category("AC17"), Category("TP-083")]
    public async Task Should_HoldTheJobAndShowARefusal_When_TheSealingKeyWasRotated()
    {
        await SaveAgentAsync(World.Alpha);
        await JobAsync(World.Alpha);
        await using var rotated = StartHost(NewSecretKey(), new Dictionary<string, string>());
        using var client = ApiClient.ForHost(rotated);

        var first = await client.Gateway(GatewaySecret).ClaimRawAsync(Cancellation);
        var second = await client.Gateway(GatewaySecret).ClaimRawAsync(Cancellation);
        var agent = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);

        Expect(first, HttpStatusCode.NoContent);
        Expect(second, HttpStatusCode.NoContent);
        Assert.That(agent.KeyRefusedCode, Is.Not.Null);
    }
}
