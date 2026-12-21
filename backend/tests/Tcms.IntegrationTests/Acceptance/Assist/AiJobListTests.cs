using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>AC12, AC19 and AC20: the AI work list, its states and reasons, cancel and retry.</summary>
[TestFixture]
public sealed class AiJobListTests : AssistTest
{
    [Test, Category("AC12"), Category("TP-051")]
    public async Task Should_ReadQueued_When_TheServerAgentWillPickTheJobUp()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);

        var job = await ReadJobAsync(World.Alpha, jobId);

        Assert.Multiple(() =>
        {
            Assert.That(job.State, Is.EqualTo(AiJobState.QUEUED));
            Assert.That(job.WaitingReason, Is.Null);
        });
    }

    [Category("AC12"), Category("TP-052")]
    [TestCase("not unattended", AiJobWaitingReason.NEEDS_A_PERSON)]
    [TestCase("no agent", AiJobWaitingReason.NO_SERVER_AGENT)]
    [TestCase("off", AiJobWaitingReason.SERVER_AGENT_OFF)]
    [TestCase("refused", AiJobWaitingReason.KEY_REFUSED)]
    [TestCase("budget", AiJobWaitingReason.BUDGET_SPENT)]
    public async Task Should_WaitWithItsReason(string cause, AiJobWaitingReason reason)
    {
        var jobId = await ArrangeAsync(
            unattended: cause != "not unattended",
            agent: cause != "no agent",
            enabled: cause != "off",
            refused: cause == "refused",
            spent: cause == "budget");

        var job = await ReadJobAsync(World.Alpha, jobId);

        Assert.Multiple(() =>
        {
            Assert.That(job.State, Is.EqualTo(AiJobState.WAITING));
            Assert.That(job.WaitingReason, Is.EqualTo(reason));
        });
    }

    [Category("AC12"), Category("TP-053")]
    [TestCase(false, false, true, false, false, AiJobWaitingReason.NEEDS_A_PERSON)]
    [TestCase(true, true, false, true, false, AiJobWaitingReason.SERVER_AGENT_OFF)]
    [TestCase(true, true, true, true, true, AiJobWaitingReason.KEY_REFUSED)]
    [TestCase(false, true, false, true, true, AiJobWaitingReason.NEEDS_A_PERSON)]
    public async Task Should_NameTheFirstReason_When_SeveralHold(
        bool unattended, bool agent, bool enabled, bool refused, bool spent, AiJobWaitingReason reason)
    {
        var jobId = await ArrangeAsync(unattended, agent, enabled, refused, spent);

        var job = await ReadJobAsync(World.Alpha, jobId);

        Assert.That(job.WaitingReason, Is.EqualTo(reason));
    }

    [Test, Category("AC12"), Category("TP-054")]
    public async Task Should_ComputeTheReasonAtReadTime_WithoutWritingTheJob()
    {
        var jobId = await ArrangeAsync(unattended: true, agent: true, enabled: false, refused: false, spent: false);
        var before = await Rows.JobAsync(jobId, Cancellation);
        var waiting = await ReadJobAsync(World.Alpha, jobId);

        await SaveAgentAsync(World.Alpha, enabled: true, withKey: false);
        var queued = await ReadJobAsync(World.Alpha, jobId);

        var after = await Rows.JobAsync(jobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(waiting.State, Is.EqualTo(AiJobState.WAITING));
            Assert.That(queued.State, Is.EqualTo(AiJobState.QUEUED));
            Assert.That(after, Is.EqualTo(before));
        });
    }

    // OQ6 assumption: a job waiting out its retry delay is QUEUED with no reason.
    [Test, Category("AC12"), Category("AC18"), Category("TP-055")]
    public async Task Should_ReadQueued_When_ARetryIsNotYetDue()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha, Due() with { NextAttemptAt = Now.AddMinutes(5), Attempts = 1 });

        var job = await ReadJobAsync(World.Alpha, jobId);

        Assert.Multiple(() =>
        {
            Assert.That(job.State, Is.EqualTo(AiJobState.QUEUED));
            Assert.That(job.WaitingReason, Is.Null);
        });
    }

    [Category("AC20"), Category("TP-056")]
    [TestCase("RUNNING", AiJobState.RUNNING)]
    [TestCase("DONE", AiJobState.DONE)]
    [TestCase("FAILED", AiJobState.FAILED)]
    [TestCase("CANCELLED", AiJobState.CANCELLED)]
    public async Task Should_ReadTheStoredStateAsItself(string stored, AiJobState shown)
    {
        var jobId = await JobAsync(World.Alpha, Due() with { Status = stored, LeaseUntil = Now.AddMinutes(10) });

        var job = await ReadJobAsync(World.Alpha, jobId);

        Assert.Multiple(() =>
        {
            Assert.That(job.State, Is.EqualTo(shown));
            Assert.That(job.WaitingReason, Is.Null);
        });
    }

    [Test, Category("AC20"), Category("TP-057")]
    public async Task Should_FilterByEachShownState_AndRefuseAnUnknownOne()
    {
        await SaveAgentAsync(World.Alpha);
        var seeded = new Dictionary<string, Guid>
        {
            ["QUEUED"] = await JobAsync(World.Alpha),
            ["WAITING"] = await JobAsync(World.Alpha, Due() with { Unattended = false }),
            ["RUNNING"] = await JobAsync(World.Alpha, Due() with { Status = "RUNNING", LeaseUntil = Now.AddMinutes(10) }),
            ["DONE"] = await JobAsync(World.Alpha, Due() with { Status = "DONE" }),
            ["FAILED"] = await JobAsync(World.Alpha, Due() with { Status = "FAILED" }),
            ["CANCELLED"] = await JobAsync(World.Alpha, Due() with { Status = "CANCELLED" }),
        };
        var jobs = Ai.AiJobs(await SessionAsync(World.Milo));

        var found = new Dictionary<string, Guid>();
        foreach (var state in seeded.Keys)
        {
            var page = await jobs.ListAsync(World.Alpha, Cancellation, ("state", state));
            found[state] = page.Items.Single().Id;
        }

        var unknown = await jobs.ListRawAsync(World.Alpha, Cancellation, ("state", "PENDING"));

        Assert.That(found, Is.EqualTo(seeded));
        Expect(unknown, HttpStatusCode.BadRequest);
    }

    // The spec says "createdAt descending, then id"; the index of the data model puts the id descending too.
    [Test, Category("AC20"), Category("TP-057")]
    public async Task Should_PageNewestFirst_ThenById()
    {
        var old = await JobAsync(World.Alpha, Due() with { CreatedAt = Now.AddHours(-2) });
        var first = await JobAsync(World.Alpha);
        var second = await JobAsync(World.Alpha);
        var jobs = Ai.AiJobs(await SessionAsync(World.Milo));

        var head = await jobs.ListAsync(World.Alpha, Cancellation, ("size", "2"));
        var tail = await jobs.ListAsync(World.Alpha, Cancellation, ("size", "2"), ("page", "1"));

        Guid[] newest = [first, second];
        Assert.Multiple(() =>
        {
            Assert.That(head.Total, Is.EqualTo(3));
            Assert.That(head.Size, Is.EqualTo(2));
            Assert.That(tail.Page, Is.EqualTo(1));
            Assert.That(head.Items.Select(j => j.Id), Is.EqualTo(newest.OrderByDescending(id => id.ToString("D"), StringComparer.Ordinal)));
            Assert.That(tail.Items.Select(j => j.Id), Is.EqualTo(new[] { old }));
        });
    }

    // TP-058's "reader" has no persona (no role holds project:read without project:contribute): Milo, a Member, reads.
    [Test, Category("AC7"), Category("AC20"), Category("TP-058")]
    public async Task Should_ShowAJobOnlyToSomeoneWhoReadsItsProject()
    {
        var alphaJob = await JobAsync(World.Alpha);
        var betaJob = await JobAsync(World.Beta);
        var umbraJob = await JobAsync(World.UmbraProject);
        var milo = Ai.AiJobs(await SessionAsync(World.Milo));
        var nina = Ai.AiJobs(await SessionAsync(World.Nina));

        var member = await milo.GetRawAsync(World.Alpha, alphaJob, Cancellation);
        var noGrant = await nina.GetRawAsync(World.Alpha, alphaJob, Cancellation);
        var noGrantList = await nina.ListRawAsync(World.Alpha, Cancellation);
        var sibling = await milo.GetRawAsync(World.Alpha, betaJob, Cancellation);
        var foreign = await milo.GetRawAsync(World.Alpha, umbraJob, Cancellation);

        Expect(member, HttpStatusCode.OK);
        Expect(noGrant, HttpStatusCode.NotFound);
        Expect(noGrantList, HttpStatusCode.NotFound);
        Expect(sibling, HttpStatusCode.NotFound);
        Expect(foreign, HttpStatusCode.NotFound);
    }

    [Test, Category("AC20"), Category("TP-059")]
    public async Task Should_SayWhoTriggeredAndWhoPaid_WithTheModelAndTokens()
    {
        await SaveAgentAsync(World.Alpha);
        var automatic = await JobAsync(World.Alpha);
        var check = await Ai.ServerAgents(await SessionAsync(World.Mara)).CheckRawAsync(World.Alpha, Cancellation);
        Expect(check, HttpStatusCode.Accepted);
        var byPerson = ApiClient.Deserialize<AiJob>(check);
        var personRun = await JobAsync(World.Alpha, Due() with { CreatedAt = Now.AddHours(-1), Unattended = false });

        var waiting = await ReadJobAsync(World.Alpha, automatic);
        var claimed = await ClaimAsync();
        await ReportAsync(claimed.LeaseId, Result("DONE"));
        var agentRun = await ReadJobAsync(World.Alpha, claimed.JobId);
        var claim = await Ai.AiJobs(await SessionAsync(World.Milo)).ClaimRawAsync(World.Alpha, personRun, Cancellation);
        Expect(claim, HttpStatusCode.OK);
        var paid = await ReadJobAsync(World.Alpha, personRun);

        Assert.Multiple(() =>
        {
            Assert.That(waiting.RequestedBy, Is.Null);
            Assert.That(waiting.Payer, Is.Null);
            Assert.That(waiting.PaidBy, Is.Null);
            Assert.That(byPerson.RequestedBy?.Id, Is.EqualTo(World.Mara));
            Assert.That(agentRun.Payer, Is.EqualTo(AiJobPayer.SERVER_AGENT));
            Assert.That(agentRun.PaidBy, Is.Null);
            Assert.That(agentRun.Provider, Is.EqualTo("anthropic"));
            Assert.That(agentRun.Model, Is.EqualTo(Sonnet));
            Assert.That(agentRun.InputTokens, Is.EqualTo(120));
            Assert.That(agentRun.OutputTokens, Is.EqualTo(45));
            Assert.That(paid.Payer, Is.EqualTo(AiJobPayer.PERSON));
            Assert.That(paid.PaidBy?.Id, Is.EqualTo(World.Milo));
        });
    }

    [Category("AC19"), Category("TP-060")]
    [TestCase("waiting", HttpStatusCode.OK)]
    [TestCase("queued", HttpStatusCode.OK)]
    [TestCase("RUNNING", HttpStatusCode.OK)]
    [TestCase("DONE", HttpStatusCode.Conflict)]
    [TestCase("FAILED", HttpStatusCode.Conflict)]
    [TestCase("CANCELLED", HttpStatusCode.Conflict)]
    public async Task Should_CancelOnlyAnOpenJob(string from, HttpStatusCode expected)
    {
        if (from == "queued")
        {
            await SaveAgentAsync(World.Alpha);
        }

        var jobId = await JobAsync(World.Alpha, from is "waiting" or "queued"
            ? Due()
            : Due() with { Status = from, LeaseUntil = Now.AddMinutes(10) });

        var response = await Ai.AiJobs(await SessionAsync(World.Milo)).CancelRawAsync(World.Alpha, jobId, Cancellation);

        Expect(response, expected);
        if (expected == HttpStatusCode.OK)
        {
            Assert.That(ApiClient.Deserialize<AiJob>(response).State, Is.EqualTo(AiJobState.CANCELLED));
        }
    }

    // "Without project:contribute" is the CI credential: no person's role holds project:read without it.
    [Test, Category("AC18"), Category("AC19"), Category("TP-061")]
    public async Task Should_Answer403ToSomeoneWhoCannotContribute_AndLetAMemberAct()
    {
        var open = await JobAsync(World.Alpha);
        var failed = await JobAsync(World.Alpha, Due() with { Status = "FAILED" });
        var ci = Ai.AiJobs(await CiTokenAsync(World.Alpha));
        var milo = Ai.AiJobs(await SessionAsync(World.Milo));

        var ciCancel = await ci.CancelRawAsync(World.Alpha, open, Cancellation);
        var ciRetry = await ci.RetryRawAsync(World.Alpha, failed, Cancellation);
        var memberCancel = await milo.CancelRawAsync(World.Alpha, open, Cancellation);
        var memberRetry = await milo.RetryRawAsync(World.Alpha, failed, Cancellation);

        Expect(ciCancel, HttpStatusCode.Forbidden);
        Expect(ciRetry, HttpStatusCode.Forbidden);
        Expect(memberCancel, HttpStatusCode.OK);
        Expect(memberRetry, HttpStatusCode.OK);
    }

    [Test, Category("AC19"), Category("TP-062")]
    public async Task Should_StayCancelledAndCountTheTokens_When_DoneIsReportedAfterACancel()
    {
        await SaveAgentAsync(World.Alpha);
        await JobAsync(World.Alpha);
        var claimed = await ClaimAsync();
        Expect(
            await Ai.AiJobs(await SessionAsync(World.Milo)).CancelRawAsync(World.Alpha, claimed.JobId, Cancellation),
            HttpStatusCode.OK);

        var report = await ReportRawAsync(claimed.LeaseId, Result("DONE"));

        Expect(report, HttpStatusCode.Conflict);
        var job = await ReadJobAsync(World.Alpha, claimed.JobId);
        var leases = await Rows.LeasesOfAsync(claimed.JobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(job.State, Is.EqualTo(AiJobState.CANCELLED));
            Assert.That(job.InputTokens, Is.EqualTo(120));
            Assert.That(job.OutputTokens, Is.EqualTo(45));
            Assert.That(leases, Is.Zero);
        });
    }

    [Test, Category("AC14"), Category("AC19"), Category("TP-063")]
    public async Task Should_NotBeClaimable_When_AWaitingJobIsCancelled()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);
        var milo = Ai.AiJobs(await SessionAsync(World.Milo));
        Expect(await milo.CancelRawAsync(World.Alpha, jobId, Cancellation), HttpStatusCode.OK);

        var gateway = await GatewayClaimRawAsync();
        var person = await milo.ClaimRawAsync(World.Alpha, jobId, Cancellation);

        Expect(gateway, HttpStatusCode.NoContent);
        Expect(person, HttpStatusCode.Conflict);
        Assert.That(ApiClient.Deserialize<Problem>(person).Type, Is.EqualTo("job-not-claimable"));
    }

    [Test, Category("AC18"), Category("TP-064")]
    public async Task Should_ReturnAFailedJobToPendingKeepingItsTokens_When_Retried()
    {
        var jobId = await JobAsync(World.Alpha, Due() with { Status = "FAILED", Attempts = 3, InputTokens = 300, OutputTokens = 90 });

        var response = await Ai.AiJobs(await SessionAsync(World.Milo)).RetryRawAsync(World.Alpha, jobId, Cancellation);

        Expect(response, HttpStatusCode.OK);
        var row = await Rows.JobAsync(jobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(row["status"], Is.EqualTo("PENDING"));
            Assert.That(row["attempts"], Is.EqualTo(0));
            Assert.That(row["input_tokens"], Is.EqualTo(300L));
            Assert.That(row["output_tokens"], Is.EqualTo(90L));
        });
    }

    [Category("AC18"), Category("TP-064")]
    [TestCase("PENDING")]
    [TestCase("RUNNING")]
    [TestCase("DONE")]
    [TestCase("CANCELLED")]
    public async Task Should_Answer409_When_AJobThatDidNotFailIsRetried(string status)
    {
        var jobId = await JobAsync(World.Alpha, Due() with { Status = status, LeaseUntil = Now.AddMinutes(10) });

        var response = await Ai.AiJobs(await SessionAsync(World.Milo)).RetryRawAsync(World.Alpha, jobId, Cancellation);

        Expect(response, HttpStatusCode.Conflict);
    }

    // The only enqueue F6 has is the check, whose dedupe key is per project, so the rule is proven through it.
    [Category("AC12"), Category("TP-065")]
    [TestCase("DONE")]
    [TestCase("CANCELLED")]
    public async Task Should_KeepOneOpenCheckPerProject_AndAllowANewOneAfterItEnds(string ending)
    {
        await SaveAgentAsync(World.Alpha);
        await SaveAgentAsync(World.Beta);
        var mara = Ai.ServerAgents(await SessionAsync(World.Mara));
        var bella = Ai.ServerAgents(await SessionAsync(World.Bella));

        var first = await CheckAsync(mara, World.Alpha);
        var again = await CheckAsync(mara, World.Alpha);
        var elsewhere = await CheckAsync(bella, World.Beta);
        if (ending == "CANCELLED")
        {
            Expect(
                await Ai.AiJobs(await SessionAsync(World.Milo)).CancelRawAsync(World.Alpha, first, Cancellation),
                HttpStatusCode.OK);
        }
        else
        {
            await Rows.ExecuteAsync("UPDATE ai_job SET status = 'DONE' WHERE id = @id", Cancellation, ("id", first));
        }

        var after = await CheckAsync(mara, World.Alpha);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(first));
            Assert.That(elsewhere, Is.Not.EqualTo(first));
            Assert.That(after, Is.Not.EqualTo(first));
        });
    }

    private async Task<Guid> CheckAsync(Tcms.IntegrationTests.Harness.Clients.ServerAgentClient agents, Guid projectId)
    {
        var response = await agents.CheckRawAsync(projectId, Cancellation);
        Expect(response, HttpStatusCode.Accepted);
        return ApiClient.Deserialize<AiJob>(response).Id;
    }

    private async Task<Guid> ArrangeAsync(bool unattended, bool agent, bool enabled, bool refused, bool spent)
    {
        if (agent)
        {
            await SaveAgentAsync(World.Alpha, enabled: enabled, budget: 1_000);
            if (refused)
            {
                await Seed.ServerAgentRefusedAsync(World.Company, World.Alpha, Now, Cancellation);
            }

            if (spent)
            {
                await SpentAsync(World.Alpha, 1_000);
            }
        }

        return await JobAsync(World.Alpha, Due() with { Unattended = unattended });
    }
}
