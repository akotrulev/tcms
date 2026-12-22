using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// When sheets are asked for: at the cut, by a person, after a fix, after a move, and no longer after a close (spec
/// <c>docs/specs/2026-12-20-area-packs-design.md</c>, "When it is written, and on whose key", AC1, AC2, AC9, AC10, AC18 and AC19; cases
/// <c>docs/test-cases/044-area-packs.md</c>).
/// </summary>
public sealed class PackWritingTests : PackWriteTest
{
    private const string FailedNote = "Refund of 500.01 EUR needed no second approver";

    [Test, Category("AC1"), Category("AC19"), Category("TP-029")]
    public async Task Should_WriteEveryIssuesSheetUnasked_When_AReleaseIsCutInAProjectWithAServerAgent()
    {
        await SaveAgentAsync(World.Alpha);
        await PackWriteSplitAsync(2);
        var refund = await PackWriteDoneAsync("Refund a card payment", Payments);
        var receipt = await PackWriteDoneAsync("Email the receipt", Payments);
        var staffList = await PackWriteDoneAsync("Staff refund list", Payments);
        var sessions = await PackWriteDoneAsync("Delete stale sessions nightly");

        await PackWriteCutAsync(Release);
        var queued = await PackWriteJobsAsync();
        var unattended = await PackWriteUnattendedAsync(queued);
        var runs = await PackWriteRunOfferedAsync();
        var packs = await MemberPacksAsync();
        var first = await packs.PackAsync(Release, Payments, 1, Cancellation);
        var second = await packs.PackAsync(Release, Payments, 2, Cancellation);
        var noArea = await packs.PackAsync(Release, null, 1, Cancellation);
        var finished = await PackWriteJobsAsync();

        var issues = first.Issues.Concat(second.Issues).Concat(noArea.Issues).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(
                queued.Select(job => job.SubjectKey),
                Is.EquivalentTo(new[] { PackWriteKey(Payments, 1), PackWriteKey(Payments, 2), PackWriteKey(null, 1) }));
            Assert.That(queued.Select(job => job.SubjectId), Is.All.EqualTo(Release));
            Assert.That(queued.Select(job => job.State), Is.All.EqualTo(AiJobState.QUEUED));
            Assert.That(queued.Select(job => job.RequestedBy?.Id), Is.All.EqualTo(World.Mara));
            Assert.That(unattended, Is.EqualTo(new[] { true, true, true }));
            Assert.That(runs.Select(run => run.JobId), Is.EquivalentTo(queued.Select(job => job.Id)));
            Assert.That(
                runs.Select(run => string.Join(' ', run.Tools.Order(StringComparer.Ordinal))),
                Is.All.EqualTo("tcms_open_doc_page tcms_read_pack tcms_write_pack"));
            Assert.That(first.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { refund, receipt }));
            Assert.That(second.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { staffList }));
            Assert.That(noArea.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { sessions }));
            Assert.That(issues.Select(issue => issue.Entry?.Body), Is.All.EqualTo(PackWriteBodies.Sheet));
            Assert.That(
                issues.Select(issue => issue.Entry?.Questions.SingleOrDefault()?.Question), Is.All.EqualTo(PackWriteBodies.Question));
            Assert.That(
                issues.Select(issue => issue.Entry?.Questions.SingleOrDefault()?.Assume), Is.All.EqualTo(PackWriteBodies.Assumption));
            Assert.That(finished.Select(job => job.Id), Is.EquivalentTo(queued.Select(job => job.Id)), "no further job");
            Assert.That(finished.Select(job => job.State), Is.All.EqualTo(AiJobState.DONE));
        });
    }

    [Test, Category("AC2"), Category("TP-030")]
    public async Task Should_WaitThenRunOnTheMembersKey_When_ThereIsNoServerAgent()
    {
        await PackWriteDoneAsync("Refund a card payment", Payments);
        await PackWriteDoneAsync("Reset a password by email", Accounts);
        await PackWriteDoneAsync("Delete stale sessions nightly");

        await PackWriteCutAsync(Release);
        var waiting = await PackWriteJobsAsync();
        await PackWriteCancelOpenJobsAsync();
        var assistant = await AssistantPacksAsync();
        var byAToken = await assistant.WriteRawAsync(Release, PackWriteBodies.OnePart(Payments, 1), Cancellation);
        await PackWriteDrainAsync();
        var afterTheToken = PackWriteOpen(await PackWriteJobsAsync());
        var onePart = await PackWriteAskAsync(PackWriteBodies.OnePart(Payments, 1));
        var asked = PackWriteOpen(await PackWriteJobsAsync());
        Assert.That(asked, Has.Count.EqualTo(1), "one part was asked for");
        var paid = await PackWriteRunAsMemberAsync(asked[0].Id);
        var everyPart = await PackWriteAskAsync(PackWriteBodies.EveryPart());
        var rest = PackWriteOpen(await PackWriteJobsAsync());
        var restUnattended = await PackWriteUnattendedAsync(rest);

        var otherParts = new[] { PackWriteKey(Accounts, 1), PackWriteKey(null, 1) };
        Assert.Multiple(() =>
        {
            Assert.That(waiting, Has.Count.EqualTo(3));
            Assert.That(waiting.Select(job => job.State), Is.All.EqualTo(AiJobState.WAITING));
            Assert.That(waiting.Select(job => job.WaitingReason), Is.All.EqualTo(AiJobWaitingReason.NO_SERVER_AGENT));
            Assert.That(waiting.Select(job => job.Payer), Is.All.Null);
            AssertProblem(byAToken, HttpStatusCode.Forbidden, "person-required");
            Assert.That(afterTheToken, Is.Empty);
            Assert.That(onePart.Parts.Select(part => PackWriteKey(part.AreaId, part.Part)), Is.EqualTo(new[] { PackWriteKey(Payments, 1) }));
            Assert.That(asked[0].SubjectKey, Is.EqualTo(PackWriteKey(Payments, 1)));
            Assert.That(asked[0].State, Is.EqualTo(AiJobState.WAITING));
            Assert.That(asked[0].RequestedBy?.Id, Is.EqualTo(World.Milo));
            Assert.That(paid.State, Is.EqualTo(AiJobState.DONE));
            Assert.That(paid.Payer, Is.EqualTo(AiJobPayer.PERSON));
            Assert.That(paid.PaidBy?.Id, Is.EqualTo(World.Milo));
            Assert.That(everyPart.Parts.Select(part => PackWriteKey(part.AreaId, part.Part)), Is.EquivalentTo(otherParts));
            Assert.That(rest.Select(job => job.SubjectKey), Is.EquivalentTo(otherParts));
            Assert.That(rest.Select(job => job.RequestedBy?.Id), Is.All.EqualTo(World.Milo));
            Assert.That(restUnattended, Is.EqualTo(new[] { false, false }));
        });
    }

    [Test, Category("AC9"), Category("TP-031")]
    public async Task Should_AskForAFreshDraftAndListTheIssueToReTest_When_AFailedIssuesFixReachesDone()
    {
        await SaveAgentAsync(World.Alpha);
        var refund = await PackWriteDoneAsync("Refund a card payment", Payments);
        var receipt = await PackWriteDoneAsync("Email the receipt", Payments);
        var password = await PackWriteDoneAsync("Reset a password by email", Accounts);
        await PackWriteCutAsync(Release);
        var atTheCut = await PackWriteCancelOpenJobsAsync();
        await PackWriteDraftAsync(await AssistantPacksAsync(), refund, receipt, password);

        await PackWriteFailAndFixAsync(refund, FailedNote);
        var packs = await MemberPacksAsync();
        var pack = await packs.PackAsync(Release, Payments, 1, Cancellation);
        var prompt = await packs.PromptAsync(Release, Payments, 1, Cancellation);
        var jobs = PackWriteOpen(await PackWriteJobsAsync());
        var unattended = await PackWriteUnattendedAsync(jobs);

        var fixedIssue = pack.Issues.Single(issue => issue.Key == refund);
        var untouched = pack.Issues.Single(issue => issue.Key == receipt);
        Assert.Multiple(() =>
        {
            Assert.That(atTheCut, Has.Count.EqualTo(2), "the cut's jobs, one per part");
            Assert.That(fixedIssue.TestState, Is.EqualTo(IssueTestState.RETEST));
            Assert.That(fixedIssue.Failed?.Note, Is.EqualTo(FailedNote));
            Assert.That(fixedIssue.Entry?.Body, Is.EqualTo("draft one"));
            Assert.That(fixedIssue.Entry?.RedraftRequested, Is.True);
            Assert.That(fixedIssue.Entry?.BeforeFix, Is.True);
            Assert.That(untouched.Entry?.RedraftRequested, Is.False);
            Assert.That(jobs.Select(job => job.SubjectKey), Is.EqualTo(new[] { PackWriteKey(Payments, 1) }));
            Assert.That(jobs.Select(job => job.RequestedBy), Is.All.Null);
            Assert.That(unattended, Is.EqualTo(new[] { true }));
            Assert.That(PackWriteText.Listed(prompt, refund, "re-test"), Is.True, prompt);
            Assert.That(prompt, Does.Contain("Ready to re-test").IgnoreCase);
            Assert.That(prompt, Does.Contain(FailedNote));
        });
    }

    [Test, Category("AC9"), Category("AC5"), Category("TP-032")]
    public async Task Should_KeepAHeldEntryAsWrittenBeforeTheFix_When_AFailedIssuesFixReachesDone()
    {
        var refund = await PackWriteDoneAsync("Refund a card payment", Payments);
        var receipt = await PackWriteDoneAsync("Email the receipt", Payments);
        await PackWriteCutAsync(Release);
        await PackWriteCancelOpenJobsAsync();
        var packs = await MemberPacksAsync();
        await packs.SaveAsync(Release, refund, PackWriteBodies.Entry("Nora's line"), Cancellation);
        await PackWriteDraftAsync(await AssistantPacksAsync(), receipt);

        await PackWriteFailAndFixAsync(refund, FailedNote);
        var fixedPack = await (await MemberPacksAsync()).PackAsync(Release, Payments, 1, Cancellation);
        var prompt = await (await MemberPacksAsync()).PromptAsync(Release, Payments, 1, Cancellation);
        await PackWriteAskAsync(PackWriteBodies.RedraftPart(Payments, 1));
        var redrafted = await (await MemberPacksAsync()).PackAsync(Release, Payments, 1, Cancellation);
        await PackWriteAskAsync(PackWriteBodies.Keys(refund));
        var named = await (await MemberPacksAsync()).PackAsync(Release, Payments, 1, Cancellation);

        var kept = fixedPack.Issues.Single(issue => issue.Key == refund);
        Assert.Multiple(() =>
        {
            Assert.That(kept.TestState, Is.EqualTo(IssueTestState.RETEST));
            Assert.That(kept.Entry?.Body, Is.EqualTo("Nora's line"));
            Assert.That(kept.Entry?.Held, Is.True);
            Assert.That(kept.Entry?.RedraftRequested, Is.False);
            Assert.That(kept.Entry?.BeforeFix, Is.True);
            Assert.That(PackWriteText.Listed(prompt, refund, "re-test"), Is.True, prompt);
            Assert.That(
                redrafted.Issues.Single(issue => issue.Key == refund).Entry?.RedraftRequested,
                Is.False,
                "a redraft of the part skips a held entry");
            Assert.That(redrafted.Issues.Single(issue => issue.Key == receipt).Entry?.RedraftRequested, Is.True);
            Assert.That(named.Issues.Single(issue => issue.Key == refund).Entry?.RedraftRequested, Is.True);
        });
    }

    [Test, Category("AC10"), Category("TP-033")]
    public async Task Should_AskForThatPartOnly_When_AnIssueWithNoEntryMovesIntoIt()
    {
        await SaveAgentAsync(World.Alpha);
        await PackWriteSplitAsync(2);
        var refund = await PackWriteDoneAsync("Refund a card payment", Payments);
        var receipt = await PackWriteDoneAsync("Email the receipt", Payments);
        var staffList = await PackWriteDoneAsync("Staff refund list", Payments);
        await PackWriteCutAsync(Release);
        var atTheCut = await PackWriteCancelOpenJobsAsync();
        await PackWriteDraftAsync(await AssistantPacksAsync(), receipt, staffList);

        await new AreaClient(Ai, await SessionAsync(World.Mara)).MovePartAsync(Release, refund, 2, Cancellation);
        await PackWriteDrainAsync();
        var jobs = PackWriteOpen(await PackWriteJobsAsync());
        var unattended = await PackWriteUnattendedAsync(jobs);
        var second = await (await MemberPacksAsync()).PackAsync(Release, Payments, 2, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(atTheCut, Has.Count.EqualTo(2), "the cut's jobs, one per part");
            Assert.That(jobs.Select(job => job.SubjectKey), Is.EqualTo(new[] { PackWriteKey(Payments, 2) }));
            Assert.That(jobs.Select(job => job.RequestedBy), Is.All.Null);
            Assert.That(unattended, Is.EqualTo(new[] { true }));
            Assert.That(second.Issues.Select(issue => issue.Key), Is.EquivalentTo(new[] { refund, staffList }));
            Assert.That(second.Issues.Single(issue => issue.Key == refund).Entry, Is.Null);
        });
    }

    [Test, Category("AC18"), Category("TP-034")]
    public async Task Should_GiveEveryPartAJob_When_APersonAsksOnAReleaseCutWhileAiWasOff()
    {
        await PackWriteCutWithAiOffAsync(("Refund a card payment", Payments), ("Reset a password by email", Accounts));
        var atTheCut = await PackWriteJobsAsync();
        await SaveAgentAsync(World.Alpha);

        var result = await PackWriteAskAsync(PackWriteBodies.EveryPart());
        var jobs = await PackWriteJobsAsync();
        var unattended = await PackWriteUnattendedAsync(jobs);
        var serverClaim = await GatewayClaimRawAsync();

        var everyPart = new[] { PackWriteKey(Payments, 1), PackWriteKey(Accounts, 1) };
        Assert.Multiple(() =>
        {
            Assert.That(atTheCut, Is.Empty);
            Assert.That(result.Parts.Select(part => PackWriteKey(part.AreaId, part.Part)), Is.EquivalentTo(everyPart));
            Assert.That(jobs.Select(job => job.SubjectKey), Is.EquivalentTo(everyPart));
            Assert.That(jobs.Select(job => job.RequestedBy?.Id), Is.All.EqualTo(World.Milo));
            Assert.That(unattended, Is.EqualTo(new[] { false, false }));
            Assert.That(serverClaim.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "asked jobs run on the asker's account");
        });
    }

    [Test, Category("AC18"), Category("TP-035")]
    public async Task Should_CancelThatReleasesWaitingJobs_When_TheReleaseCloses()
    {
        var frontend = await PackWriteStackAsync("Frontend", "3.1.0");
        var refund = await PackWriteDoneAsync("Refund a card payment", Payments);
        var password = await PackWriteDoneAsync("Reset a password by email", Accounts);
        await PackWriteDoneAsync("Receipt download button", stack: frontend);
        await PackWriteCutAsync(Release);
        await PackWriteCutAsync(frontend.Release);
        var waiting = await PackWriteJobsAsync();

        await PackWriteCloseAsync(refund, password);
        var closed = await PackWriteJobsAsync();
        var otherRelease = await PackWriteJobsAsync(frontend.Release);
        var again = await (await MemberPacksAsync()).WriteRawAsync(Release, PackWriteBodies.EveryPart(), Cancellation);
        await PackWriteDrainAsync();
        var afterAsking = await PackWriteJobsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(waiting.Select(job => job.State), Is.EqualTo(new[] { AiJobState.WAITING, AiJobState.WAITING }));
            Assert.That(closed.Select(job => job.Id), Is.EquivalentTo(waiting.Select(job => job.Id)));
            Assert.That(closed.Select(job => job.State), Is.All.EqualTo(AiJobState.CANCELLED));
            Assert.That(otherRelease.Select(job => job.State), Is.EqualTo(new[] { AiJobState.WAITING }));
            AssertProblem(again, HttpStatusCode.UnprocessableEntity, "release-frozen");
            Assert.That(afterAsking.Select(job => job.Id), Is.EquivalentTo(waiting.Select(job => job.Id)));
        });
    }

    [Test, Category("AC3"), Category("AC18"), Category("TP-036")]
    public async Task Should_QueueNoOtherRun_When_ARunEndsHavingWrittenNothing()
    {
        await SaveAgentAsync(World.Alpha);
        await PackWriteDoneAsync("Refund a card payment", Payments);
        await PackWriteCutAsync(Release);
        var queued = await PackWriteJobsAsync();

        var run = await ClaimAsync();
        await ReportAsync(run.LeaseId, Result("DONE"));
        await PackWriteDrainAsync();
        var after = await PackWriteJobsAsync();
        var next = await GatewayClaimRawAsync();

        Assert.Multiple(() =>
        {
            Assert.That(run.Kind, Is.EqualTo(JobKind));
            Assert.That(queued.Select(job => job.Id), Is.EqualTo(new[] { run.JobId }));
            Assert.That(after.Select(job => job.Id), Is.EqualTo(new[] { run.JobId }));
            Assert.That(after.Select(job => job.State), Is.EqualTo(new[] { AiJobState.DONE }));
            Assert.That(next.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }
}
