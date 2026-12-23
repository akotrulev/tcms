using System.Globalization;
using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// AC20, AC21 and AC24 of <c>docs/specs/2026-12-20-what-happened-design.md</c>: the daily digest, a person's request for
/// one and the Manager's switch.
/// </summary>
[TestFixture]
public sealed class DigestJobTests : DigestTest
{
    // ---- AC24: the switch ----

    [Test, Category("AC24"), Category("TP-006")]
    public async Task Should_QueueNoneForThatProjectOnly_When_AManagerSwitchesTheDailyDigestOff()
    {
        await SaveAgentAsync(World.Alpha);
        await SaveAgentAsync(World.Beta);
        await DigestChangeAsync(World.Alpha);
        await DigestChangeAsync(World.Beta);
        Expect(await DigestSwitchRawAsync(World.Mara, World.Alpha, dailyDigest: false), HttpStatusCode.OK);
        DigestAdvanceTo(DigestFirstHour);

        await DigestRunAsync();

        Assert.That(await DigestJobsAsync(World.Alpha), Is.Empty, "the switched-off project");
        Assert.That(await DigestJobsAsync(World.Beta), Has.Count.EqualTo(1), "the project still switched on");

        var asked = await DigestAskAsync(World.Milo, World.Alpha);

        var stored = await DigestJobsAsync(World.Alpha);
        Assert.That(stored.Select(job => job.Id), Is.EqualTo(new[] { asked.Id }));
        Assert.Multiple(() =>
        {
            Assert.That(stored[0].Unattended, Is.False, "a person's request");
            Assert.That(stored[0].RequestedBy, Is.EqualTo(World.Milo));
        });
    }

    [Test, Category("AC24"), Category("TP-091")]
    public async Task Should_KeepTheSwitchOff_When_ALaterSaveLeavesItOutOrAMemberTriesToSwitchItOn()
    {
        await SaveAgentAsync(World.Alpha);
        var manager = Ai.ServerAgents(await SessionAsync(World.Mara));
        Assert.That((await manager.GetAsync(World.Alpha, Cancellation)).DailyDigest, Is.True, "on by default");

        Expect(await DigestSwitchRawAsync(World.Mara, World.Alpha, dailyDigest: false), HttpStatusCode.OK);
        Assert.That((await manager.GetAsync(World.Alpha, Cancellation)).DailyDigest, Is.False, "switched off");

        Expect(await DigestSwitchRawAsync(World.Mara, World.Alpha, dailyDigest: null), HttpStatusCode.OK);
        Assert.That((await manager.GetAsync(World.Alpha, Cancellation)).DailyDigest, Is.False, "kept when left out");

        var member = await DigestSwitchRawAsync(World.Milo, World.Alpha, dailyDigest: true);

        Expect(member, HttpStatusCode.Forbidden);
        Assert.That((await manager.GetAsync(World.Alpha, Cancellation)).DailyDigest, Is.False, "a Member's save");
    }

    // ---- AC20: the daily queue ----

    [Test, Category("AC20"), Category("TP-081")]
    public async Task Should_QueueOneUnattendedJobForThose24Hours_When_AProjectWithAServerAgentChanged()
    {
        await SaveAgentAsync(World.Alpha);
        await DigestChangeAsync(World.Alpha);
        DigestAdvanceTo(DigestFirstHour);

        await DigestRunAsync();

        var jobs = await DigestJobsAsync(World.Alpha);
        Assert.That(jobs, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(jobs[0].Title, Is.EqualTo("Digest — ALP"));
            Assert.That(jobs[0].DedupeKey, Is.EqualTo(DigestKind));
            Assert.That(jobs[0].Status, Is.EqualTo("PENDING"));
            Assert.That(jobs[0].Unattended, Is.True);
            Assert.That(jobs[0].RequestedBy, Is.Null);
            Assert.That(jobs[0].PeriodFrom, Is.EqualTo(new DateTimeOffset(2026, 12, 16, 4, 0, 0, TimeSpan.Zero)));
            Assert.That(jobs[0].PeriodTo, Is.EqualTo(new DateTimeOffset(2026, 12, 17, 4, 0, 0, TimeSpan.Zero)));
        });

        var claimed = await DigestServerClaimAsync();

        Assert.Multiple(() =>
        {
            Assert.That(claimed.JobId, Is.EqualTo(jobs[0].Id));
            Assert.That(claimed.Kind, Is.EqualTo(DigestKind));
            Assert.That(claimed.Tools, Is.EquivalentTo(new[] { "tcms_read_home", "tcms_write_digest" }));
            Assert.That(claimed.Instructions, Is.Not.Empty);
        });
        Assert.That((await DigestJobsAsync(World.Alpha))[0].Payer, Is.EqualTo("SERVER_AGENT"));
    }

    [Test, Category("AC20"), Category("TP-082")]
    public async Task Should_QueueOnlyForTheProjectThatChangedWithinTheLast24Hours()
    {
        await DigestChangeAsync(World.Alpha);
        await DigestChangeAsync(World.Beta);

        // Each agent is set up only when its project must be judged, so the 04:00 pass in between finds none.
        DigestAdvanceTo(new DateTimeOffset(2026, 12, 17, 8, 59, 59, TimeSpan.Zero));
        await SaveAgentAsync(World.Alpha);
        await SaveAgentAsync(World.UmbraProject);
        await DigestRunAsync();

        Assert.That(await DigestJobsAsync(World.Alpha), Has.Count.EqualTo(1), "changed 23:59:59 ago");
        Assert.That(await DigestJobsAsync(World.UmbraProject), Is.Empty, "only its settings changed");

        DigestAdvanceTo(new DateTimeOffset(2026, 12, 17, 9, 0, 1, TimeSpan.Zero));
        await SaveAgentAsync(World.Beta);
        await DigestRunAsync();

        Assert.That(await DigestJobsAsync(World.Beta), Is.Empty, "changed 24:00:01 ago");
        Assert.That(await DigestJobsAsync(World.UmbraProject), Is.Empty, "only its settings changed");
    }

    [Category("AC20"), Category("TP-083")]
    [TestCase("no server agent")]
    [TestCase("agent off")]
    [TestCase("key refused")]
    [TestCase("budget spent")]
    public async Task Should_QueueNone_When_TheServerAgentCannotRun(string condition)
    {
        switch (condition)
        {
            case "no server agent":
                break;
            case "agent off":
                await SaveAgentAsync(World.Alpha, enabled: false);
                break;
            case "key refused":
                await SaveAgentAsync(World.Alpha);
                await Seed.ServerAgentRefusedAsync(World.Company, World.Alpha, Now, Cancellation);
                break;
            case "budget spent":
                await SaveAgentAsync(World.Alpha, budget: 1_000);
                await SpentAsync(World.Alpha, 1_000);
                break;
            default:
                Assert.Fail($"Unknown condition '{condition}'.");
                break;
        }

        await SaveAgentAsync(World.Beta);
        await DigestChangeAsync(World.Alpha);
        await DigestChangeAsync(World.Beta);
        DigestAdvanceTo(DigestFirstHour);

        await DigestRunAsync();

        Assert.That(await DigestJobsAsync(World.Alpha), Is.Empty, condition);
        Assert.That(await DigestJobsAsync(World.Beta), Has.Count.EqualTo(1), "the project whose agent can run");
    }

    [Test, Category("AC20"), Category("TP-084")]
    public async Task Should_QueueNothing_When_AiIsOffOnTheInstance()
    {
        await SaveAgentAsync(World.Alpha);
        await DigestChangeAsync(World.Alpha);
        await using var off = StartHost(
            SecretKey, new Dictionary<string, string> { ["Tcms:Assist:Enabled"] = "false" });
        DigestLetAMinutePass();
        off.Time.Advance(TimeSpan.FromMinutes(1));

        await DigestRunAsync(off);

        Assert.That(await DigestJobCountAsync(), Is.Zero, "with AI off");

        await DigestRunAsync();

        Assert.That(await DigestJobsAsync(World.Alpha), Has.Count.EqualTo(1), "the same project with AI on");
    }

    [Test, Category("AC20"), Category("TP-085")]
    public async Task Should_StoreOneJob_When_TheQueueRunsTwice()
    {
        await SaveAgentAsync(World.Alpha);
        await DigestChangeAsync(World.Alpha);
        DigestLetAMinutePass();

        await DigestRunAsync();
        await DigestRunAsync();

        Assert.That(await DigestJobsAsync(World.Alpha), Has.Count.EqualTo(1));
    }

    [Test, Category("AC20"), Category("TP-085")]
    public async Task Should_StoreOneJob_When_TwoHostsRunTheQueueAtOnce()
    {
        await SaveAgentAsync(World.Alpha);
        await DigestChangeAsync(World.Alpha);
        await using var second = StartHost(SecretKey, new Dictionary<string, string>());
        DigestLetAMinutePass();
        second.Time.Advance(TimeSpan.FromMinutes(1));

        await Task.WhenAll(DigestRunAsync(), DigestRunAsync(second));

        Assert.That(await DigestJobsAsync(World.Alpha), Has.Count.EqualTo(1));
    }

    [Test, Category("AC20"), Category("TP-085")]
    public async Task Should_QueueNoSecondJobSinceTheDigestHour_When_TheFirstHasEnded()
    {
        await SaveAgentAsync(World.Alpha);
        await DigestChangeAsync(World.Alpha);
        DigestAdvanceTo(DigestFirstHour);
        await DigestRunAsync();
        var claimed = await DigestServerClaimAsync();
        await ReportAsync(claimed.LeaseId, Result("DONE"));

        DigestAdvanceTo(new DateTimeOffset(2026, 12, 17, 5, 0, 0, TimeSpan.Zero));
        await DigestChangeAsync(World.Alpha);
        DigestLetAMinutePass();
        await DigestRunAsync();

        Assert.That(await DigestJobsAsync(World.Alpha), Has.Count.EqualTo(1), "one since 04:00 today");

        DigestAdvanceTo(new DateTimeOffset(2026, 12, 18, 4, 0, 0, TimeSpan.Zero));
        await DigestRunAsync();

        var jobs = await DigestJobsAsync(World.Alpha);
        Assert.That(jobs, Has.Count.EqualTo(2), "the next day's");
        Assert.Multiple(() =>
        {
            Assert.That(jobs[1].PeriodFrom, Is.EqualTo(new DateTimeOffset(2026, 12, 17, 4, 0, 0, TimeSpan.Zero)));
            Assert.That(jobs[1].PeriodTo, Is.EqualTo(new DateTimeOffset(2026, 12, 18, 4, 0, 0, TimeSpan.Zero)));
        });
    }

    [Test, Category("AC20"), Category("TP-086")]
    public async Task Should_QueueNone_When_TheProjectIsArchived()
    {
        await SaveAgentAsync(World.Alpha);
        await SaveAgentAsync(World.Beta);
        await DigestChangeAsync(World.Alpha);
        await DigestChangeAsync(World.Beta);
        await Ai.Projects(await SessionAsync(World.Mara))
            .ArchiveAsync(World.Alpha, new ProjectArchiveInput(true), HttpStatusCode.OK, Cancellation);
        DigestLetAMinutePass();

        await DigestRunAsync();

        Assert.That(await DigestJobsAsync(World.Alpha), Is.Empty, "the archived project");
        Assert.That(await DigestJobsAsync(World.Beta), Has.Count.EqualTo(1), "the live project");
    }

    // ---- AC21: asking for a digest ----

    [Test, Category("AC21"), Category("TP-087")]
    public async Task Should_QueueAJobForTheirOwnKeyThatWaitsForAPerson_When_AMemberAsks()
    {
        await SaveAgentAsync(World.Alpha);

        var job = await DigestAskAsync(World.Milo, World.Alpha);

        Assert.Multiple(() =>
        {
            Assert.That(job.Kind, Is.EqualTo(DigestKind));
            Assert.That(job.Title, Is.EqualTo("Digest — ALP"));
            Assert.That(job.State, Is.EqualTo(AiJobState.WAITING));
            Assert.That(job.WaitingReason, Is.EqualTo(AiJobWaitingReason.NEEDS_A_PERSON));
            Assert.That(job.RequestedBy?.Id, Is.EqualTo(World.Milo));
        });
        var stored = await DigestJobsAsync(World.Alpha);
        Assert.That(stored.Select(row => row.Id), Is.EqualTo(new[] { job.Id }));
        Assert.Multiple(() =>
        {
            Assert.That(stored[0].Unattended, Is.False);
            Assert.That(stored[0].DedupeKey, Is.EqualTo(DigestKind));
        });
        var listed = await Ai.AiJobs(await SessionAsync(World.Mara)).ListAsync(World.Alpha, Cancellation);
        Assert.That(listed.Items.Select(item => item.Id), Does.Contain(job.Id), "on the AI work page");
        Expect(await GatewayClaimRawAsync(), HttpStatusCode.NoContent);

        var claim = await Ai.AiJobs(await SessionAsync(World.Milo)).ClaimRawAsync(World.Alpha, job.Id, Cancellation);

        Expect(claim, HttpStatusCode.OK);
        Assert.That(
            ApiClient.Deserialize<AiJobRun>(claim).Tools,
            Is.EquivalentTo(new[] { "tcms_read_home", "tcms_write_digest" }));
        var run = (await DigestJobsAsync(World.Alpha))[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.Payer, Is.EqualTo("PERSON"));
            Assert.That(run.PaidBy, Is.EqualTo(World.Milo));
        });
    }

    [Test, Category("AC21"), Category("TP-088")]
    public async Task Should_AnswerTheOpenJob_When_AskedAgain()
    {
        var first = await DigestAskAsync(World.Milo, World.Alpha);

        var again = await DigestAskAsync(World.Bo, World.Alpha);

        Assert.That(again.Id, Is.EqualTo(first.Id));
        Assert.That((await DigestJobsAsync(World.Alpha)).Select(job => job.Id), Is.EqualTo(new[] { first.Id }));
    }

    [Test, Category("AC21"), Category("TP-088")]
    public async Task Should_AnswerTheDailyJob_When_AskedWhileItIsOpen()
    {
        await SaveAgentAsync(World.Alpha);
        await DigestChangeAsync(World.Alpha);
        DigestLetAMinutePass();
        await DigestRunAsync();
        var daily = await DigestJobsAsync(World.Alpha);
        Assert.That(daily, Has.Count.EqualTo(1), "the daily job");

        var asked = await DigestAskAsync(World.Milo, World.Alpha);

        Assert.That(asked.Id, Is.EqualTo(daily[0].Id));
        var stored = await DigestJobsAsync(World.Alpha);
        Assert.That(stored, Has.Count.EqualTo(1));
        Assert.That(stored[0].Unattended, Is.True, "still the server agent's");
    }

    [Category("AC21"), Category("TP-089")]
    [TestCase(null, "2026-12-10T00:00:00Z")]
    [TestCase("1d", "2026-12-16T00:00:00Z")]
    [TestCase("7d", "2026-12-10T00:00:00Z")]
    [TestCase("30d", "2026-11-17T00:00:00Z")]
    public async Task Should_SetTheJobsPeriodFromSince(string? since, string expectedFrom)
    {
        await DigestAskAsync(World.Milo, World.Alpha, since);

        var jobs = await DigestJobsAsync(World.Alpha);
        Assert.That(jobs, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(
                jobs[0].PeriodFrom,
                Is.EqualTo(DateTimeOffset.Parse(expectedFrom, CultureInfo.InvariantCulture)));
            Assert.That(jobs[0].PeriodTo, Is.EqualTo(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero)));
        });
    }

    [Category("AC21"), Category("TP-089")]
    [TestCase("2d")]
    [TestCase("7D")]
    [TestCase("week")]
    public async Task Should_Answer400AndStoreNothing_When_SinceIsNotOneOfTheThree(string since)
    {
        var response = await DigestRequestRawAsync(World.Milo, World.Alpha, since);

        Expect(response, HttpStatusCode.BadRequest);
        Assert.That(await DigestJobCountAsync(), Is.Zero);
    }

    [Test, Category("AC21"), Category("TP-090")]
    public async Task Should_Answer403PersonRequired_When_AnAssistantTokenAsks()
    {
        var assistant = await AssistantAsync(World.Milo, World.Alpha);

        var response = await new DigestClient(Ai, assistant.Secret)
            .RequestRawAsync(World.Alpha, since: null, Cancellation);

        AreaRefusal.AssertProblem(response, HttpStatusCode.Forbidden, "person-required");
        Assert.That(await DigestJobCountAsync(), Is.Zero);
    }

    [Test, Category("AC21"), Category("TP-090")]
    public async Task Should_Answer409AssistDisabled_When_AiIsOffOnTheInstance()
    {
        var session = await IssuedSessionAsync(World.Milo, World.Company);

        var response = await new DigestClient(Api, session).RequestRawAsync(World.Alpha, since: null, Cancellation);

        AreaRefusal.AssertProblem(response, HttpStatusCode.Conflict, "assist-disabled");
        Assert.That(await DigestJobCountAsync(), Is.Zero);
    }

    [Test, Category("AC21"), Category("TP-090")]
    public async Task Should_Answer404_When_TheCallerHasNoGrantOnTheProject()
    {
        var response = await DigestRequestRawAsync(World.Nina, World.Alpha);

        Expect(response, HttpStatusCode.NotFound);
        Assert.That(await DigestJobCountAsync(), Is.Zero);
    }
}
