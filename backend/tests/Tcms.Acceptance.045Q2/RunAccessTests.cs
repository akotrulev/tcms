using System.Net;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// Who reports a run, one test per credential (spec <c>docs/specs/2026-12-20-runbooks-and-runs-design.md</c>, AC17; scenarios TP-025–029 of
/// <c>docs/test-plans/045-runbooks-and-runs.md</c>; TD2's table W-RA).
/// </summary>
public sealed class RunAccessTests : RunStartAiTest
{
    [Test, Category("AC17"), Category("TP-025")]
    public async Task Should_LetOnlyTheStarterReport_When_AMembersSessionStartedTheRun()
    {
        var test = await RunStartCutWithTestAsync();
        var starter = await RunsAsync(World.Milo);
        var another = await RunsAsync(World.Bo);
        var manager = await RunsAsync(World.Mara);
        var anothersAssistant = RunsWith((await AssistantAsync(World.Bo, World.Alpha)).Secret);
        var run = await RunStartAsync(starter);
        await starter.ResultAsync(Release, run.Id, test.Id, RunStartBodies.Passed("asked at 512.00"), Cancellation);
        var intruding = RunStartBodies.Failed("not mine");

        var bySession = await another.ResultRawAsync(Release, run.Id, test.Id, intruding, Cancellation);
        var byAssistant = await anothersAssistant.ResultRawAsync(Release, run.Id, test.Id, intruding, Cancellation);
        var byManager = await manager.ResultRawAsync(Release, run.Id, test.Id, intruding, Cancellation);

        var read = await starter.GetAsync(Release, run.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(run.StartedBy.Id, Is.EqualTo(World.Milo));
            Assert.That(bySession.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), bySession.Content);
            Assert.That(byAssistant.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byAssistant.Content);
            Assert.That(byManager.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byManager.Content);
            Assert.That(read.Results.Select(result => result.Observed), Is.EqualTo(new[] { "asked at 512.00" }));
        });
    }

    [Test, Category("AC17"), Category("TP-026")]
    public async Task Should_StartAndReport_When_ThePersonsOwnAssistantAsks()
    {
        var test = await RunStartCutWithTestAsync();
        var person = await RunsAsync(World.Milo);
        var assistant = RunsWith((await AssistantAsync(World.Milo, World.Alpha)).Secret);
        var bySession = await RunStartAsync(person);

        await assistant.ResultAsync(Release, bySession.Id, test.Id, RunStartBodies.Passed("for her run"), Cancellation);
        var own = await RunStartAsync(assistant);
        await assistant.ResultAsync(Release, own.Id, test.Id, RunStartBodies.Passed("its own run"), Cancellation);

        var earlier = await person.GetAsync(Release, bySession.Id, Cancellation);
        var read = await person.GetAsync(Release, own.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(earlier.Results.Select(result => result.Observed), Is.EqualTo(new[] { "for her run" }));
            Assert.That(read.StartedBy.Id, Is.EqualTo(World.Milo));
            Assert.That(read.Results.Select(result => result.Observed), Is.EqualTo(new[] { "its own run" }));
        });
    }

    [Test, Category("AC17"), Category("TP-027")]
    public async Task Should_RefuseTheInAppAssistant_When_ItStartsOrReportsForItsOwnPerson()
    {
        var test = await RunStartCutWithTestAsync();
        var person = await RunsAsync(World.Milo);
        var run = await RunStartAsync(person);
        var inApp = RunsWith((await OpenSessionAsync(World.Milo, World.Alpha)).Token);

        var start = await inApp.StartRawAsync(Release, RunStartBodies.Start(Payments, 1), Cancellation);
        var result = await inApp.ResultRawAsync(Release, run.Id, test.Id, RunStartBodies.Passed("by the app"), Cancellation);

        var runs = await person.ListAsync(Release, Payments, 1, Cancellation);
        var read = await person.GetAsync(Release, run.Id, Cancellation);
        AssertProblem(start, HttpStatusCode.Forbidden, "assistant-not-allowed");
        AssertProblem(result, HttpStatusCode.Forbidden, "assistant-not-allowed");
        Assert.Multiple(() =>
        {
            Assert.That(
                runs.Select(summary => (summary.Id, summary.Status)),
                Is.EqualTo(new[] { (run.Id, RunbookRunStatus.RUNNING) }));
            Assert.That(read.Results, Is.Empty);
        });
    }

    [Test, Category("AC17"), Category("TP-028")]
    public async Task Should_RefuseTheServerAgent_When_ItStartsOrReports()
    {
        var test = await RunStartCutWithTestAsync();
        var person = await RunsAsync(World.Milo);
        var run = await RunStartAsync(person);
        var agent = RunsWith(await AgentCredentialAsync());

        var start = await agent.StartRawAsync(Release, RunStartBodies.Start(Payments, 1), Cancellation);
        var result = await agent.ResultRawAsync(Release, run.Id, test.Id, RunStartBodies.Passed("by the agent"), Cancellation);

        var runs = await person.ListAsync(Release, Payments, 1, Cancellation);
        var read = await person.GetAsync(Release, run.Id, Cancellation);
        AssertProblem(start, HttpStatusCode.Forbidden, "assistant-not-allowed");
        AssertProblem(result, HttpStatusCode.Forbidden, "assistant-not-allowed");
        Assert.Multiple(() =>
        {
            Assert.That(
                runs.Select(summary => (summary.Id, summary.Status)),
                Is.EqualTo(new[] { (run.Id, RunbookRunStatus.RUNNING) }));
            Assert.That(read.Results, Is.Empty);
        });
    }

    [Test, Category("AC17"), Category("TP-029")]
    public async Task Should_RefuseACiCredential_When_ItStartsReportsOrListsRuns()
    {
        var test = await RunStartCutWithTestAsync();
        var person = await RunsAsync(World.Milo);
        var run = await RunStartAsync(person);
        var ci = RunsWith(await CiTokenAsync(World.Alpha));

        var start = await ci.StartRawAsync(Release, RunStartBodies.Start(Payments, 1), Cancellation);
        var result = await ci.ResultRawAsync(Release, run.Id, test.Id, RunStartBodies.Passed("by CI"), Cancellation);
        var list = await ci.ListRawAsync(Release, Payments, 1, Cancellation);

        var runs = await person.ListAsync(Release, Payments, 1, Cancellation);
        var read = await person.GetAsync(Release, run.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(start.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), start.Content);
            Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), result.Content);
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), list.Content);
            Assert.That(
                runs.Select(summary => (summary.Id, summary.Status)),
                Is.EqualTo(new[] { (run.Id, RunbookRunStatus.RUNNING) }));
            Assert.That(read.Results, Is.Empty);
        });
    }
}

/// <summary>
/// Who reaches a run at all (spec <c>docs/specs/2026-12-20-runbooks-and-runs-design.md</c>, AC23's run half; scenario TP-032).
/// </summary>
public sealed class RunIsolationTests : RunStartTest
{
    [Test, Category("AC23"), Category("TP-032")]
    public async Task Should_AnswerNotFoundAndChangeNothing_When_ACallerOfAnotherCompanyOrWithNoGrantAsks()
    {
        await RunStartCutAsync("Refund a card payment");
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var button = await TaskInAsync(frontend, "Receipt download button", Payments);
        await DoneAsync(button);
        await CutAsync(frontend.Release);
        var test = await RunStartRunbookTestAsync("Refund above the limit");
        var run = await RunStartAsync(NoraAssistantRuns);
        var file = await VerdictDraftAsync(NoraAssistant, "refund.png", "image/png");
        await NoraAssistantRuns.ResultAsync(
            Release, run.Id, test.Id, RunStartBodies.Passed("asked").With("draftIds", new[] { file }), Cancellation);
        var target = new RunStartTarget(World.Project, Release, Payments, run.Id, test.Id, file);
        var before = await NoraRuns.GetRawAsync(Release, run.Id, Cancellation);

        var outsider = await RunStartSweep.AnswersAsync(RunsAs(World.Outsider), target, Cancellation);
        var noGrant = await RunStartSweep.AnswersAsync(RunsAs(World.NoGrant), target, Cancellation);
        var read = await NoraRuns.GetRawAsync(frontend.Release, run.Id, Cancellation);
        var result = await NoraRuns.ResultRawAsync(
            frontend.Release, run.Id, test.Id, RunStartBodies.Passed("elsewhere"), Cancellation);
        var served = await NoraRuns.FileRawAsync(frontend.Release, run.Id, file, null, Cancellation);
        var removal = await NoraRuns.RemoveFileRawAsync(frontend.Release, run.Id, file, Cancellation);
        var after = await NoraRuns.GetRawAsync(Release, run.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outsider, Is.EqualTo(RunStartSweepAnswers.Every(HttpStatusCode.NotFound)), "another company");
            Assert.That(noGrant, Is.EqualTo(RunStartSweepAnswers.Every(HttpStatusCode.NotFound)), "no grant on the project");
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "under another release: " + read.Content);
            Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "under another release: " + result.Content);
            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "under another release: " + served.Content);
            Assert.That(removal.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "under another release: " + removal.Content);
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
            Assert.That(after.Content, Is.EqualTo(before.Content));
        });
    }
}
