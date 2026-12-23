using System.Net;
using Microsoft.AspNetCore.Hosting;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>AC15, AC16, AC17 and AC18: what a report does to the job, the agent and the budget; and the telemetry (TP-224).</summary>
[TestFixture]
public sealed class AiJobResultTests : AssistTest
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

    [Test, Category("AC10"), Category("AC20"), Category("TP-084")]
    public async Task Should_FinishTheJobAndDropItsLease_When_DoneIsReported()
    {
        var claimed = await ClaimedAsync();

        await ReportAsync(claimed.LeaseId, Result("DONE").With("summary", "The project is Alpha Payments."));
        var again = await ReportRawAsync(claimed.LeaseId, Result("DONE"));

        Expect(again, HttpStatusCode.NotFound);
        var job = await ReadJobAsync(World.Alpha, claimed.JobId);
        var leases = await Rows.LeasesOfAsync(claimed.JobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(job.State, Is.EqualTo(AiJobState.DONE));
            Assert.That(job.FinishedAt, Is.EqualTo(Now));
            Assert.That(job.Provider, Is.EqualTo("anthropic"));
            Assert.That(job.Model, Is.EqualTo(Sonnet));
            Assert.That(job.InputTokens, Is.EqualTo(120));
            Assert.That(job.OutputTokens, Is.EqualTo(45));
            Assert.That(job.Summary, Is.EqualTo("The project is Alpha Payments."));
            Assert.That(leases, Is.Zero);
        });
    }

    [Category("AC14"), Category("TP-085")]
    [TestCase("unknown", HttpStatusCode.NotFound)]
    [TestCase("expired", HttpStatusCode.NotFound)]
    [TestCase("malformed", HttpStatusCode.BadRequest)]
    [TestCase("no secret", HttpStatusCode.Unauthorized)]
    public async Task Should_RefuseAReportWithoutALiveLeaseOrTheSecret(string attempt, HttpStatusCode expected)
    {
        var claimed = await ClaimedAsync();
        var lease = attempt switch
        {
            "unknown" => Ids.NewId().ToString("D"),
            "malformed" => "not-a-lease",
            _ => claimed.LeaseId.ToString("D"),
        };
        if (attempt == "expired")
        {
            Host.Time.Advance(TimeSpan.FromMinutes(15));
        }

        var secret = attempt == "no secret" ? string.Empty : GatewaySecret;

        var response = await Ai.Gateway(secret).ReportRawAsync(lease, Result("DONE"), Cancellation);

        Expect(response, expected);
    }

    // The body has no companyId; the API ignores a member it does not know.
    [Test, Category("AC7"), Category("TP-086")]
    public async Task Should_TakeTheCompanyFromTheLease_NeverFromTheBody()
    {
        await SaveAgentAsync(World.UmbraProject);
        var acmeJob = await JobAsync(World.Alpha);
        var umbraJob = await JobAsync(World.UmbraProject);
        var claimed = await ClaimAsync();

        var response = await ReportRawAsync(claimed.LeaseId, Result("DONE").With("companyId", World.Company.ToString("D")));

        Expect(response, HttpStatusCode.NoContent);
        var acme = await Rows.JobAsync(acmeJob, Cancellation);
        var umbra = await Rows.JobAsync(umbraJob, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(claimed.JobId, Is.EqualTo(umbraJob));
            Assert.That(acme["status"], Is.EqualTo("PENDING"));
            Assert.That(acme["input_tokens"], Is.EqualTo(0L));
            Assert.That(umbra["input_tokens"], Is.EqualTo(120L));
        });
    }

    [Test, Category("AC18"), Category("TP-087")]
    public async Task Should_RetryAfterOneThenFiveMinutes_AndFailOnTheThird()
    {
        var first = await ClaimedAsync();
        await ReportAsync(first.LeaseId, Result("RETRY", errorCode: "byo_provider_error"));
        var afterFirst = await Rows.JobAsync(first.JobId, Cancellation);
        Host.Time.Advance(TimeSpan.FromSeconds(59));
        var early = await GatewayClaimRawAsync();
        Host.Time.Advance(TimeSpan.FromSeconds(1));
        var second = await ClaimAsync();
        await ReportAsync(second.LeaseId, Result("RETRY", errorCode: "byo_provider_error"));
        Host.Time.Advance(TimeSpan.FromSeconds(299));
        var earlyAgain = await GatewayClaimRawAsync();
        Host.Time.Advance(TimeSpan.FromSeconds(1));
        var third = await ClaimAsync();
        await ReportAsync(third.LeaseId, Result("RETRY", errorCode: "byo_provider_error"));

        Expect(early, HttpStatusCode.NoContent);
        Expect(earlyAgain, HttpStatusCode.NoContent);
        var job = await ReadJobAsync(World.Alpha, first.JobId);
        Assert.Multiple(() =>
        {
            Assert.That(afterFirst["status"], Is.EqualTo("PENDING"));
            Assert.That(job.State, Is.EqualTo(AiJobState.FAILED));
            Assert.That(job.ErrorCode, Is.EqualTo("byo_provider_error"));
            Assert.That(job.InputTokens, Is.EqualTo(360));
            Assert.That(job.OutputTokens, Is.EqualTo(135));
        });
    }

    [Test, Category("AC18"), Category("TP-088")]
    public async Task Should_NotRetryAFailedJobByItself()
    {
        var claimed = await ClaimedAsync();
        await ReportAsync(claimed.LeaseId, Result("FAILED", errorCode: "byo_provider_error"));

        Host.Time.Advance(TimeSpan.FromDays(1));
        var response = await GatewayClaimRawAsync();

        Expect(response, HttpStatusCode.NoContent);
    }

    [Test, Category("AC18"), Category("TP-089")]
    public async Task Should_RunAgainAndEndDone_When_AMemberRetriesAFailedJob()
    {
        var claimed = await ClaimedAsync();
        await ReportAsync(claimed.LeaseId, Result("FAILED", errorCode: "byo_provider_error"));
        Expect(
            await Ai.AiJobs(await SessionAsync(World.Milo)).RetryRawAsync(World.Alpha, claimed.JobId, Cancellation),
            HttpStatusCode.OK);

        var second = await ClaimAsync();
        await ReportAsync(second.LeaseId, Result("DONE"));

        Assert.That((await ReadJobAsync(World.Alpha, claimed.JobId)).State, Is.EqualTo(AiJobState.DONE));
    }

    [Category("AC16"), Category("TP-090")]
    [TestCase("run-limit")]
    [TestCase("run-timeout")]
    public async Task Should_FailForGood_When_ARunHitsItsLimit(string code)
    {
        var claimed = await ClaimedAsync();

        await ReportAsync(claimed.LeaseId, Result("FAILED", errorCode: code));
        Host.Time.Advance(TimeSpan.FromDays(1));
        var next = await GatewayClaimRawAsync();

        Expect(next, HttpStatusCode.NoContent);
        var job = await ReadJobAsync(World.Alpha, claimed.JobId);
        Assert.Multiple(() =>
        {
            Assert.That(job.State, Is.EqualTo(AiJobState.FAILED));
            Assert.That(job.ErrorCode, Is.EqualTo(code));
        });
    }

    [Category("AC14"), Category("AC19"), Category("TP-091")]
    [TestCase("DONE", AiJobState.DONE)]
    [TestCase("FAILED", AiJobState.FAILED)]
    [TestCase("RETRY", AiJobState.QUEUED)]
    [TestCase("KEY_REFUSED", AiJobState.WAITING)]
    public async Task Should_ApplyEachOutcomeToARunningJob_AndThenHoldNoLease(string outcome, AiJobState state)
    {
        var claimed = await ClaimedAsync();

        await ReportAsync(claimed.LeaseId, Result(outcome));
        var again = await ReportRawAsync(claimed.LeaseId, Result(outcome));

        Expect(again, HttpStatusCode.NotFound);
        Assert.That((await ReadJobAsync(World.Alpha, claimed.JobId)).State, Is.EqualTo(state));
    }

    [Category("AC14"), Category("AC19"), Category("TP-091")]
    [TestCase("DONE")]
    [TestCase("FAILED")]
    [TestCase("RETRY")]
    [TestCase("KEY_REFUSED")]
    public async Task Should_Answer409_When_AnOutcomeArrivesForACancelledJob(string outcome)
    {
        var claimed = await ClaimedAsync();
        Expect(
            await Ai.AiJobs(await SessionAsync(World.Milo)).CancelRawAsync(World.Alpha, claimed.JobId, Cancellation),
            HttpStatusCode.OK);

        var response = await ReportRawAsync(claimed.LeaseId, Result(outcome));

        Expect(response, HttpStatusCode.Conflict);
        Assert.That((await ReadJobAsync(World.Alpha, claimed.JobId)).State, Is.EqualTo(AiJobState.CANCELLED));
    }

    [Category("AC20"), Category("TP-092")]
    [TestCase("negative tokens")]
    [TestCase("no model")]
    [TestCase("unknown outcome")]
    public async Task Should_Answer400AndChangeNothing_When_TheReportIsInvalid(string defect)
    {
        var claimed = await ClaimedAsync();
        var body = defect switch
        {
            "negative tokens" => Result("DONE", inputTokens: -1),
            "no model" => Result("DONE").Without("model"),
            _ => Result("FINISHED"),
        };
        var before = await Rows.JobAsync(claimed.JobId, Cancellation);

        var response = await ReportRawAsync(claimed.LeaseId, body);

        Expect(response, HttpStatusCode.BadRequest);
        Assert.That(await Rows.JobAsync(claimed.JobId, Cancellation), Is.EqualTo(before));
    }

    [Test, Category("AC17"), Category("TP-093")]
    public async Task Should_MarkTheAgentAndHoldItsJobs_When_TheKeyIsRefused()
    {
        var claimed = await ClaimedAsync();
        var other = await JobAsync(World.Alpha);

        await ReportAsync(claimed.LeaseId, Result("KEY_REFUSED", errorCode: "byo_key_rejected"));
        var next = await GatewayClaimRawAsync();

        Expect(next, HttpStatusCode.NoContent);
        var agent = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);
        var row = (await Rows.AgentsOfAsync(World.Alpha, Cancellation))[0];
        var refused = await ReadJobAsync(World.Alpha, claimed.JobId);
        var held = await ReadJobAsync(World.Alpha, other);
        Assert.Multiple(() =>
        {
            Assert.That(agent.KeyRefusedCode, Is.EqualTo("byo_key_rejected"));
            Assert.That(row["key_refused_at"], Is.Not.Null);
            Assert.That(refused.WaitingReason, Is.EqualTo(AiJobWaitingReason.KEY_REFUSED));
            Assert.That(held.WaitingReason, Is.EqualTo(AiJobWaitingReason.KEY_REFUSED));
        });
    }

    [Test, Category("AC15"), Category("AC17"), Category("TP-094")]
    public async Task Should_LeaveAnotherProjectsAgentClaimable_When_OneKeyIsRefused()
    {
        var claimed = await ClaimedAsync();
        await SaveAgentAsync(World.Beta);
        var betaJob = await JobAsync(World.Beta);

        await ReportAsync(claimed.LeaseId, Result("KEY_REFUSED", errorCode: "byo_key_rejected"));
        var next = await ClaimAsync();

        Assert.That(next.JobId, Is.EqualTo(betaJob));
    }

    [Test, Category("AC13"), Category("AC17"), Category("TP-095")]
    public async Task Should_MarkNoAgent_When_APersonsKeyIsRefused()
    {
        await SaveAgentAsync(World.Alpha);
        var jobId = await JobAsync(World.Alpha);
        var response = await Ai.AiJobs(await SessionAsync(World.Milo)).ClaimRawAsync(World.Alpha, jobId, Cancellation);
        Expect(response, HttpStatusCode.OK);

        await ReportAsync(ApiClient.Deserialize<AiJobRun>(response).LeaseId, Result("KEY_REFUSED", errorCode: "byo_key_rejected"));

        var agent = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);
        var row = await Rows.JobAsync(jobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(agent.KeyRefusedCode, Is.Null);
            Assert.That(row["status"], Is.EqualTo("PENDING"));
        });
    }

    [Test, Category("AC17"), Category("TP-096")]
    public async Task Should_RunTheHeldJob_When_ANewKeyIsSaved()
    {
        var claimed = await ClaimedAsync();
        await ReportAsync(claimed.LeaseId, Result("KEY_REFUSED", errorCode: "byo_key_rejected"));
        var fresh = StagedKey("FRESH");

        await SaveAgentAsync(World.Alpha, fresh);
        var queued = await ReadJobAsync(World.Alpha, claimed.JobId);
        var again = await ClaimAsync();
        await ReportAsync(again.LeaseId, Result("DONE"));

        var done = await ReadJobAsync(World.Alpha, claimed.JobId);
        Assert.Multiple(() =>
        {
            Assert.That(queued.State, Is.EqualTo(AiJobState.QUEUED));
            Assert.That(again.ApiKey, Is.EqualTo(fresh));
            Assert.That(done.State, Is.EqualTo(AiJobState.DONE));
        });
    }

    [Category("AC15"), Category("TP-097")]
    [TestCase(999L, HttpStatusCode.OK)]
    [TestCase(1_000L, HttpStatusCode.NoContent)]
    [TestCase(1_001L, HttpStatusCode.NoContent)]
    public async Task Should_StartNoJob_When_TheMonthsTokensReachTheBudget(long used, HttpStatusCode expected)
    {
        await SaveAgentAsync(World.Alpha, budget: 1_000);
        await SpentAsync(World.Alpha, used);
        var jobId = await JobAsync(World.Alpha);

        var response = await GatewayClaimRawAsync();

        Expect(response, expected);
        if (expected == HttpStatusCode.NoContent)
        {
            Assert.That((await ReadJobAsync(World.Alpha, jobId)).WaitingReason, Is.EqualTo(AiJobWaitingReason.BUDGET_SPENT));
        }
    }

    [Test, Category("AC15"), Category("TP-098")]
    public async Task Should_FinishAndCountARunThatCrossesTheBudget_AndStartNoOther()
    {
        await SaveAgentAsync(World.Alpha, budget: 1_000);
        await SpentAsync(World.Alpha, 999);
        await JobAsync(World.Alpha);
        await JobAsync(World.Alpha);
        var claimed = await ClaimAsync();

        await ReportAsync(claimed.LeaseId, Result("DONE", 4_000, 1_000));
        var next = await GatewayClaimRawAsync();

        Expect(next, HttpStatusCode.NoContent);
        var agent = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);
        var job = await ReadJobAsync(World.Alpha, claimed.JobId);
        Assert.Multiple(() =>
        {
            Assert.That(agent.TokensThisMonth, Is.EqualTo(5_999));
            Assert.That(job.State, Is.EqualTo(AiJobState.DONE));
        });
    }

    [Test, Category("AC15"), Category("TP-099")]
    public async Task Should_LetTheWaitingJobRun_When_AUtcMonthBegins()
    {
        Host.Time.SetUtcNow(new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero));
        await SaveAgentAsync(World.Alpha, budget: 1_000);
        await SpentAsync(World.Alpha, 1_000);
        var jobId = await JobAsync(World.Alpha);

        var december = await ReadJobAsync(World.Alpha, jobId);
        Host.Time.Advance(TimeSpan.FromSeconds(1));
        var january = await ReadJobAsync(World.Alpha, jobId);
        var claimed = await ClaimAsync();

        Assert.Multiple(() =>
        {
            Assert.That(december.WaitingReason, Is.EqualTo(AiJobWaitingReason.BUDGET_SPENT));
            Assert.That(january.State, Is.EqualTo(AiJobState.QUEUED));
            Assert.That(claimed.JobId, Is.EqualTo(jobId));
        });
    }

    // OQ10 assumption: a run's tokens count in the month it was claimed.
    [Test, Category("AC15"), Category("TP-099")]
    public async Task Should_CountARunInTheMonthItWasClaimed_When_ReportedAfterMidnight()
    {
        Host.Time.SetUtcNow(new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.Zero));
        var claimed = await ClaimedAsync();
        Host.Time.Advance(TimeSpan.FromMinutes(2));

        await ReportAsync(claimed.LeaseId, Result("DONE", 500, 0));

        var row = await Rows.JobAsync(claimed.JobId, Cancellation);
        var agent = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(row["server_agent_tokens_month"], Is.EqualTo(new DateOnly(2026, 12, 1)));
            Assert.That(agent.TokensThisMonth, Is.Zero);
        });
    }

    [Test, Category("AC15"), Category("TP-100")]
    public async Task Should_QueueTheWaitingJob_When_TheBudgetIsRaised()
    {
        await SaveAgentAsync(World.Alpha, budget: 1_000);
        await SpentAsync(World.Alpha, 1_000);
        var jobId = await JobAsync(World.Alpha);
        var before = await ReadJobAsync(World.Alpha, jobId);

        await SaveAgentAsync(World.Alpha, budget: 2_000, withKey: false);
        var after = await ReadJobAsync(World.Alpha, jobId);

        Assert.Multiple(() =>
        {
            Assert.That(before.WaitingReason, Is.EqualTo(AiJobWaitingReason.BUDGET_SPENT));
            Assert.That(after.State, Is.EqualTo(AiJobState.QUEUED));
        });
    }

    [Test, Category("AC15"), Category("AC19"), Category("TP-101")]
    public async Task Should_CountOnlyServerAgentTokens_CancelledAndFailedAttemptsIncluded()
    {
        await SaveAgentAsync(World.Alpha);
        var personJob = await JobAsync(World.Alpha, Due() with { Unattended = false });
        var milo = Ai.AiJobs(await SessionAsync(World.Milo));
        var person = await milo.ClaimRawAsync(World.Alpha, personJob, Cancellation);
        Expect(person, HttpStatusCode.OK);
        await ReportAsync(ApiClient.Deserialize<AiJobRun>(person).LeaseId, Result("DONE", 7_000, 0));
        await JobAsync(World.Alpha);
        var cancelled = await ClaimAsync();
        Expect(await milo.CancelRawAsync(World.Alpha, cancelled.JobId, Cancellation), HttpStatusCode.OK);
        Expect(await ReportRawAsync(cancelled.LeaseId, Result("DONE", 100, 0)), HttpStatusCode.Conflict);
        await JobAsync(World.Alpha);
        var failing = await ClaimAsync();
        await ReportAsync(failing.LeaseId, Result("RETRY", 20, 0));
        Host.Time.Advance(TimeSpan.FromMinutes(1));
        var again = await ClaimAsync();
        await ReportAsync(again.LeaseId, Result("FAILED", 3, 0));

        var agent = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);

        Assert.That(agent.TokensThisMonth, Is.EqualTo(123));
    }

    [Test, Category("AC15"), Category("TP-102")]
    public async Task Should_SpendEachProjectsBudgetSeparately()
    {
        await SaveAgentAsync(World.Alpha, budget: 1_000);
        await SaveAgentAsync(World.Beta, budget: 1_000);
        await SpentAsync(World.Alpha, 1_000);
        await SpentAsync(World.Beta, 250);
        await JobAsync(World.Alpha);
        var betaJob = await JobAsync(World.Beta);

        var claimed = await ClaimAsync();
        var alpha = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);
        var beta = await Ai.ServerAgents(await SessionAsync(World.Bella)).GetAsync(World.Beta, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(claimed.JobId, Is.EqualTo(betaJob));
            Assert.That(alpha.TokensThisMonth, Is.EqualTo(1_000));
            Assert.That(beta.TokensThisMonth, Is.EqualTo(250));
        });
    }

    [Test, Category("AC19"), Category("TP-103")]
    public async Task Should_EndDoneOrCancelledButNeverBoth_When_AResultRacesACancel()
    {
        var claimed = await ClaimedAsync();
        var jobs = Ai.AiJobs(await SessionAsync(World.Milo));

        var report = ReportRawAsync(claimed.LeaseId, Result("DONE"));
        var cancel = jobs.CancelRawAsync(World.Alpha, claimed.JobId, Cancellation);
        await Task.WhenAll(report, cancel);

        var reported = (await report).StatusCode;
        var cancelled = (await cancel).StatusCode;
        var state = (await ReadJobAsync(World.Alpha, claimed.JobId)).State;
        var doneWon = reported == HttpStatusCode.NoContent && cancelled == HttpStatusCode.Conflict && state == AiJobState.DONE;
        var cancelWon = cancelled == HttpStatusCode.OK && reported == HttpStatusCode.Conflict && state == AiJobState.CANCELLED;
        Assert.That(doneWon ^ cancelWon, Is.True, $"report {reported}, cancel {cancelled}, job {state}");
    }

    [Test, Category("AC14"), Category("AC15"), Category("TP-104")]
    public async Task Should_AcceptOneOfTwoReportsOfALease()
    {
        var claimed = await ClaimedAsync();

        var answers = await Task.WhenAll(
            ReportRawAsync(claimed.LeaseId, Result("DONE")), ReportRawAsync(claimed.LeaseId, Result("DONE")));

        Assert.That(
            answers.Select(a => a.StatusCode), Is.EquivalentTo(new[] { HttpStatusCode.NoContent, HttpStatusCode.NotFound }));
    }

    [Test, Category("AC14"), Category("AC15"), Category("TP-104")]
    public async Task Should_SumTheProjectsTokensExactly_When_SixReportsArriveAtOnce()
    {
        await SaveAgentAsync(World.Alpha);
        foreach (var _ in Enumerable.Range(0, 6))
        {
            await JobAsync(World.Alpha);
        }

        var leases = new List<Guid>();
        foreach (var _ in Enumerable.Range(0, 6))
        {
            leases.Add((await ClaimAsync()).LeaseId);
        }

        await Task.WhenAll(leases.Select(lease => ReportAsync(lease, Result("DONE", 100, 11))));
        var agent = await Ai.ServerAgents(await SessionAsync(World.Mara)).GetAsync(World.Alpha, Cancellation);

        Assert.That(agent.TokensThisMonth, Is.EqualTo(666));
    }

    // OQ11 assumption: the late report is accepted and the job waits for a server agent.
    [Test, Category("AC8"), Category("AC14"), Category("TP-105")]
    public async Task Should_AcceptTheLateReport_When_TheAgentWasRemovedWhileRunning()
    {
        var claimed = await ClaimedAsync();
        Expect(
            await Ai.ServerAgents(await SessionAsync(World.Mara)).RemoveRawAsync(World.Alpha, Cancellation),
            HttpStatusCode.NoContent);

        await ReportAsync(claimed.LeaseId, Result("RETRY"));

        var job = await ReadJobAsync(World.Alpha, claimed.JobId);
        Assert.That(job.WaitingReason, Is.EqualTo(AiJobWaitingReason.NO_SERVER_AGENT));
    }

    // Alone in the run: it asks for a measurement of each tcms.assist counter, and the meters are the process's and carry
    // no id, so another fixture's report at the same moment would answer for this one's.
    [Test, Category("AC9"), Category("AC25"), Category("TP-224")]
    [NonParallelizable]
    public async Task Should_EmitTheClaimAndResultSpansAndCounters_WithNothingSensitive()
    {
        var key = StagedKey("SPAN");
        await SaveAgentAsync(World.Alpha, key);
        await JobAsync(World.Alpha);

        var claimed = await ClaimAsync();
        await ReportAsync(claimed.LeaseId, Result("DONE").With("summary", "marker-summary-TP224"));

        var names = capture.SpansOf(Ai.TraceId).Select(span => span.OperationName).ToList();
        var texts = capture.SpanTextsOf(Ai.TraceId)
            .Concat(capture.Measurements.SelectMany(m => m.Tags.Values))
            .ToList();
        Assert.Multiple(() =>
        {
            Assert.That(names, Does.Contain("assist.job.claim").And.Contain("assist.job.result"));
            Assert.That(
                capture.Measurements,
                Has.Some.Matches<AssistMeasurement>(m =>
                    m.Instrument == "tcms.assist.jobs" && m.Tags.ContainsKey("outcome") && m.Tags.ContainsKey("payer")));
            Assert.That(
                capture.Measurements,
                Has.Some.Matches<AssistMeasurement>(m => m.Instrument == "tcms.assist.tokens" && m.Tags.ContainsKey("payer")));
            Assert.That(texts, Has.None.Contains(key));
            Assert.That(texts, Has.None.Contains(claimed.Credential.Token));
            Assert.That(texts, Has.None.Contains("marker-summary-TP224"));
        });
    }

    /// <summary>Alpha's agent saved, one due job, and the gateway's claim of it.</summary>
    private async Task<AiJobClaimed> ClaimedAsync()
    {
        await SaveAgentAsync(World.Alpha);
        await JobAsync(World.Alpha);
        return await ClaimAsync();
    }
}
