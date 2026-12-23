using System.Net;
using System.Text.Json;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// Plan 047 Q4: asking for case suggestions on an issue, and the job that answers (test plan 047 TP-033 to TP-037).
/// </summary>
[TestFixture]
public sealed class CaseSuggestionRequestTests : SuggestRequestTest
{
    [Test, Category("AC1"), Category("TP-033")]
    public async Task Should_StoreOneJobForTheAskerAndTheIssue_When_AMemberAsksAndNoneForATokenOrAnotherProject()
    {
        var key = await SuggestRequestFileAsync(World.Alpha, World.Milo, "Refund a card payment");
        var sibling = await SuggestRequestFileAsync(World.Beta, World.Bo, "Push a receipt to the phone");
        var assistant = (await AssistantAsync(World.Milo, World.Alpha)).Secret;
        var ci = await CiTokenAsync(World.Alpha);
        var session = await SessionAsync(World.Milo);

        var byAssistant = await SuggestRequestsAs(assistant).RequestRawAsync(key, Cancellation);
        var byCi = await SuggestRequestsAs(ci).RequestRawAsync(key, Cancellation);
        var elsewhere = await SuggestRequestsAs(session).RequestRawAsync(sibling, Cancellation);
        var storedByTheRefused = await SuggestRequestJobCountAsync();
        var jobId = await SuggestRequestsAs(session).RequestAsync(key, Cancellation);

        var listed = await Ai.AiJobs(session).ListAsync(World.Alpha, Cancellation, ("kind", SuggestKind));
        var issueId = await SuggestRequestIssueIdAsync(key);
        var stored = await SuggestRequestJobCountAsync();
        Assert.Multiple(() =>
        {
            AreaRefusal.AssertProblem(byAssistant, HttpStatusCode.Forbidden, "person-required");
            AreaRefusal.AssertProblem(byCi, HttpStatusCode.Forbidden, "person-required");
            Expect(elsewhere, HttpStatusCode.NotFound);
            Assert.That(storedByTheRefused, Is.Zero, "jobs after the three refused requests");
            Assert.That(stored, Is.EqualTo(1), "jobs after the Member's request");
            Assert.That(listed.Items.Select(job => job.Id), Is.EqualTo(new[] { jobId }));
            Assert.That(listed.Items.Select(job => job.Kind), Is.EqualTo(new[] { "case.suggest" }));
            Assert.That(listed.Items.Select(job => job.SubjectId), Is.EqualTo(new Guid?[] { issueId }));
            Assert.That(listed.Items.Select(job => job.SubjectKey), Is.EqualTo(new[] { key }));
            Assert.That(listed.Items.Select(job => job.RequestedBy?.Id), Is.EqualTo(new Guid?[] { World.Milo }));
        });
    }

    [Test, Category("AC1"), Category("TP-034")]
    public async Task Should_AnswerTheOpenJob_When_AskedAgainBeforeItEnds()
    {
        var key = await SuggestRequestFileAsync(World.Alpha, World.Milo, "Refund a card payment");
        var requests = SuggestRequestsAs(await SessionAsync(World.Milo));

        var atOnce = await Task.WhenAll(requests.RequestAsync(key, Cancellation), requests.RequestAsync(key, Cancellation));
        var whileWaiting = await requests.RequestAsync(key, Cancellation);
        var run = await SuggestRequestClaimAsync(World.Milo, atOnce[0]);
        var whileRunning = await requests.RequestAsync(key, Cancellation);
        var storedWhileOpen = await SuggestRequestJobCountAsync();
        await ReportAsync(run.LeaseId, Result("DONE"));
        var afterItEnded = await requests.RequestAsync(key, Cancellation);
        var storedAfter = await SuggestRequestJobCountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(atOnce[1], Is.EqualTo(atOnce[0]), "two requests at once");
            Assert.That(whileWaiting, Is.EqualTo(atOnce[0]), "asked again while the job waits");
            Assert.That(whileRunning, Is.EqualTo(atOnce[0]), "asked again while the job runs");
            Assert.That(storedWhileOpen, Is.EqualTo(1), "jobs while the first is open");
            Assert.That(afterItEnded, Is.Not.EqualTo(atOnce[0]), "asked again after the job ended");
            Assert.That(storedAfter, Is.EqualTo(2), "jobs after the first ended");
        });
    }

    [Test, Category("AC3"), Category("TP-035")]
    public async Task Should_WaitForTheAskersOwnPage_When_TheProjectHasAServerAgent()
    {
        await SaveAgentAsync(World.Alpha);
        var key = await SuggestRequestFileAsync(World.Alpha, World.Milo, "Refund a card payment");
        var session = await SessionAsync(World.Milo);
        var jobId = await SuggestRequestsAs(session).RequestAsync(key, Cancellation);

        var gateway = await GatewayClaimRawAsync();
        var waiting = await ReadJobAsync(World.Alpha, jobId);
        var unattended = (await Rows.JobAsync(jobId, Cancellation))["unattended"];
        var claim = await Ai.AiJobs(session).ClaimRawAsync(World.Alpha, jobId, Cancellation);
        var claimed = await Rows.JobAsync(jobId, Cancellation);

        Assert.Multiple(() =>
        {
            Expect(gateway, HttpStatusCode.NoContent);
            Assert.That(waiting.State, Is.EqualTo(AiJobState.WAITING));
            Assert.That(waiting.WaitingReason, Is.EqualTo(AiJobWaitingReason.NEEDS_A_PERSON));
            Assert.That(waiting.RequestedBy?.Id, Is.EqualTo(World.Milo));
            Assert.That(unattended, Is.False);
            Expect(claim, HttpStatusCode.OK);
            Assert.That(claimed["payer"], Is.EqualTo("PERSON"));
            Assert.That(claimed["paid_by"], Is.EqualTo(World.Milo));
        });
    }

    [Test, Category("AC3"), Category("TP-036")]
    public async Task Should_RefuseTheRequestAndStillTakeSuggestions_When_AiIsOff()
    {
        var key = await SuggestRequestFileAsync(World.Alpha, World.Milo, "Refund a card payment");
        await SuggestRequestCaseAsync();
        var assistant = (await AssistantAsync(World.Milo, World.Alpha)).Secret;
        var session = await IssuedSessionAsync(World.Milo, World.Company);
        var person = new SuggestRequestClient(Api, session);

        var refused = await person.RequestRawAsync(key, Cancellation);
        var filed = await new SuggestRequestClient(Api, assistant)
            .SuggestAsync(key, "TC-1", "Checks the refund list", Cancellation);
        var listed = await person.ListAsync(key, Cancellation);
        var stored = await SuggestRequestJobCountAsync();

        Assert.Multiple(() =>
        {
            AreaRefusal.AssertProblem(refused, HttpStatusCode.Conflict, "assist-disabled");
            Assert.That(stored, Is.Zero, "jobs after the refused request");
            Assert.That(filed.Items.Select(item => item.Added), Is.EqualTo(new[] { true }));
            Assert.That(listed.Select(item => item.CaseKey), Is.EqualTo(new[] { "TC-1" }));
        });
    }

    [Test, Category("AC15"), Category("AC6"), Category("TP-037")]
    public async Task Should_HandOverFourToolsAndAProjectBoundCredentialThatDecidesNothing_When_TheJobIsClaimed()
    {
        var key = await SuggestRequestFileAsync(World.Alpha, World.Bo, "Refund a card payment zq-title-marker");
        var sibling = await SuggestRequestFileAsync(World.Beta, World.Bo, "Push a receipt to the phone");
        await SuggestRequestCaseAsync();
        var asker = SuggestRequestsAs(await SessionAsync(World.Bo));
        var jobId = await asker.RequestAsync(key, Cancellation);

        var run = await SuggestRequestClaimAsync(World.Bo, jobId);
        var job = SuggestRequestsAs(run.Credential.Token);
        var ownMaterial = await job.MaterialRawAsync(key, Cancellation);
        var siblingMaterial = await job.MaterialRawAsync(sibling, Cancellation);
        var siblingAsTheAsker = await asker.MaterialRawAsync(sibling, Cancellation);
        var filed = await job.SuggestAsync(key, "TC-1", "Checks the refund", Cancellation);
        var suggestionId = (await asker.ListAsync(key, Cancellation)).Single().Id;
        var accept = await job.AcceptRawAsync(key, suggestionId, Cancellation);
        var reject = await job.RejectRawAsync(key, suggestionId, Cancellation);
        var waiting = await asker.ListAsync(key, Cancellation);
        var linked = await asker.LinkedAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.Kind, Is.EqualTo("case.suggest"));
            Assert.That(run.Instructions, Is.Not.Empty);
            Assert.That(run.Instructions, Does.Not.Contain("zq-title-marker"), "the issue's text in the instructions");
            Assert.That(
                run.Tools,
                Is.EquivalentTo(new[]
                {
                    "tcms_read_case_suggestions",
                    "tcms_write_case_suggestions",
                    "tcms_search_cases",
                    "tcms_open_case",
                }));
            Assert.That(JsonSerializer.Serialize(run.Input), Is.EqualTo($$"""{"issueKey":"{{key}}"}"""));
            Expect(ownMaterial, HttpStatusCode.OK);
            Expect(siblingMaterial, HttpStatusCode.NotFound);
            Expect(siblingAsTheAsker, HttpStatusCode.OK);
            Assert.That(filed.Items.Select(item => item.Added), Is.EqualTo(new[] { true }));
            AreaRefusal.AssertProblem(accept, HttpStatusCode.Forbidden, "person-required");
            AreaRefusal.AssertProblem(reject, HttpStatusCode.Forbidden, "person-required");
            Assert.That(waiting.Select(item => item.Id), Is.EqualTo(new[] { suggestionId }));
            Assert.That(linked, Is.Empty);
        });
    }
}
