using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// Who writes a finding and who decides, one credential at a time (spec <c>docs/specs/2026-12-20-findings-design.md</c>, AC11; scenarios
/// TP-024–026 of <c>docs/test-plans/046-findings.md</c>). <c>Milo</c> starts the run, <c>Bo</c> is another Member.
/// </summary>
public sealed class FindingAccessTests : RunStartAiTest
{
    [Test, Category("AC11"), Category("TP-024")]
    public async Task Should_OnlyTakeANote_When_AnAssistantAsksOnAnotherPersonsRun()
    {
        await RunStartCutWithTestAsync();
        var milo = await SessionAsync(World.Milo);
        var run = await RunStartAsync(RunsWith(milo));
        var person = RecWith(milo);
        var finding = await person.CreateAsync(Release, RecBodies.Record(run.Id, RecBodies.Bug()), Cancellation);
        var another = RecWith((await AssistantAsync(World.Bo, World.Alpha)).Secret);

        var record = await another.CreateRawAsync(Release, RecBodies.Record(run.Id, RecBodies.Bug("Not mine")), Cancellation);
        var edit = await another.UpdateRawAsync(
            Release, finding.Id, RecBodies.Update(RecBodies.Bug("Not mine"), finding.RowVersion), Cancellation);
        var note = await another.NoteRawAsync(Release, finding.Id, RecBodies.Note("seen again"), Cancellation);

        var read = await person.GetAsync(Release, finding.Id, Cancellation);
        var listed = await person.ListAsync(World.Alpha, [("releaseId", Release.ToString("D"))], Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(record.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), record.Content);
            Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), edit.Content);
            Assert.That(note.StatusCode, Is.EqualTo(HttpStatusCode.Created), note.Content);
            Assert.That(listed.Items.Select(summary => summary.Id), Is.EqualTo(new[] { finding.Id }));
            Assert.That(read.Title, Is.EqualTo(RecBodies.Title));
            Assert.That(
                read.Notes.Select(added => (added.Body, added.CreatedBy.Id, added.ByAssistant)),
                Is.EqualTo(new[] { ("seen again", World.Bo, true) }));
        });
    }

    [Test, Category("AC11"), Category("TP-025")]
    public async Task Should_RefuseToAssignChangeTheKindOrRule_When_TheCallerIsNotASignedInPerson()
    {
        await RunStartCutWithTestAsync();
        var milo = await SessionAsync(World.Milo);
        var run = await RunStartAsync(RunsWith(milo));
        var person = RecWith(milo);
        var key = (await new CutClient(Ai, await SessionAsync(World.Mara)).ContentsAsync(Release, Cancellation)).Issues.Single().Key;
        var bug = await person.CreateAsync(
            Release, RecBodies.Record(run.Id, RecBodies.Bug().With("foundInKey", key)), Cancellation);
        var question = await person.CreateAsync(
            Release, RecBodies.Record(run.Id, RecBodies.Question().With("foundInKey", key)), Cancellation);
        var own = RecWith((await AssistantAsync(World.Milo, World.Alpha)).Secret);
        var inApp = RecWith((await OpenSessionAsync(World.Milo, World.Alpha)).Token);
        var agent = RecWith(await AgentCredentialAsync());
        var ci = RecWith(await CiTokenAsync(World.Alpha));
        var bugBefore = await person.GetRawAsync(Release, bug.Id, Cancellation);
        var questionBefore = await person.GetRawAsync(Release, question.Id, Cancellation);

        var byOwn = await RecSweep.DecisionsAsync(own, Release, bug, question, World.Mara, Cancellation);
        var byInApp = await RecSweep.DecisionsAsync(inApp, Release, bug, question, World.Mara, Cancellation);
        var byAgent = await RecSweep.DecisionsAsync(agent, Release, bug, question, World.Mara, Cancellation);
        var byCi = await RecSweep.DecisionsAsync(ci, Release, bug, question, World.Mara, Cancellation);

        var bugAfter = await person.GetRawAsync(Release, bug.Id, Cancellation);
        var questionAfter = await person.GetRawAsync(Release, question.Id, Cancellation);
        var comments = await Ai.Issues(milo).CommentsAsync(key, Cancellation);
        var refused = new[] { HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden };
        Assert.Multiple(() =>
        {
            Assert.That(byOwn.Select(answer => answer.StatusCode), Is.EqualTo(refused), RecSweep.Served(byOwn));
            Assert.That(byInApp.Select(answer => answer.StatusCode), Is.EqualTo(refused), RecSweep.Served(byInApp));
            Assert.That(byAgent.Select(answer => answer.StatusCode), Is.EqualTo(refused), RecSweep.Served(byAgent));
            Assert.That(byCi.Select(answer => answer.StatusCode), Is.EqualTo(refused), RecSweep.Served(byCi));
        });
        Assert.Multiple(() =>
        {
            Assert.That(
                RecSweep.Types(byOwn),
                Is.EqualTo(new[] { "person-required", "person-required", "person-required" }),
                RecSweep.Served(byOwn));
            Assert.That(bugBefore.StatusCode, Is.EqualTo(HttpStatusCode.OK), bugBefore.Content);
            Assert.That(questionBefore.StatusCode, Is.EqualTo(HttpStatusCode.OK), questionBefore.Content);
            Assert.That(bugAfter.Content, Is.EqualTo(bugBefore.Content));
            Assert.That(questionAfter.Content, Is.EqualTo(questionBefore.Content));
            Assert.That(comments, Is.Empty, "no ruling was posted");
        });
    }

    [Test, Category("AC11"), Category("TP-026")]
    public async Task Should_WriteNothing_When_TheInAppAssistantTheServerAgentOrCiAsks()
    {
        await RunStartCutWithTestAsync();
        var milo = await SessionAsync(World.Milo);
        var run = await RunStartAsync(RunsWith(milo));
        var person = RecWith(milo);
        var draft = await Ai.Uploads(milo).DraftAsync(
            World.Alpha, "api.log", "text/plain", Encoding.UTF8.GetBytes("own log"), Cancellation);
        var finding = await person.CreateAsync(
            Release, RecBodies.Record(run.Id, RecBodies.Bug().With("draftIds", new[] { draft.Id })), Cancellation);
        var target = new RecTarget(World.Alpha, Release, run.Id, finding.Id, draft.Id, finding.RowVersion);
        var inApp = RecWith((await OpenSessionAsync(World.Milo, World.Alpha)).Token);
        var agent = RecWith(await AgentCredentialAsync());
        var ci = RecWith(await CiTokenAsync(World.Alpha));
        var before = await person.GetRawAsync(Release, finding.Id, Cancellation);

        var byInApp = await RecSweep.WritesAsync(inApp, target, Cancellation);
        var byAgent = await RecSweep.WritesAsync(agent, target, Cancellation);
        var byCi = await RecSweep.WritesAsync(ci, target, Cancellation);

        var after = await person.GetRawAsync(Release, finding.Id, Cancellation);
        var listed = await person.ListAsync(World.Alpha, [("releaseId", Release.ToString("D"))], Cancellation);
        var file = await person.FileRawAsync(Release, finding.Id, draft.Id, null, Cancellation);
        var refused = new[]
        {
            HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden,
        };
        var notAllowed = new[]
        {
            "assistant-not-allowed", "assistant-not-allowed", "assistant-not-allowed", "assistant-not-allowed",
        };
        Assert.Multiple(() =>
        {
            Assert.That(byInApp.Select(answer => answer.StatusCode), Is.EqualTo(refused), RecSweep.Served(byInApp));
            Assert.That(byAgent.Select(answer => answer.StatusCode), Is.EqualTo(refused), RecSweep.Served(byAgent));
            Assert.That(byCi.Select(answer => answer.StatusCode), Is.EqualTo(refused), RecSweep.Served(byCi));
        });
        Assert.Multiple(() =>
        {
            Assert.That(RecSweep.Types(byInApp), Is.EqualTo(notAllowed), RecSweep.Served(byInApp));
            Assert.That(RecSweep.Types(byAgent), Is.EqualTo(notAllowed), RecSweep.Served(byAgent));
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
            Assert.That(after.Content, Is.EqualTo(before.Content));
            Assert.That(listed.Total, Is.EqualTo(1));
            Assert.That(file.StatusCode, Is.EqualTo(HttpStatusCode.OK), file.Content);
        });
    }

    private RecFindingClient RecWith(string token) => new(Ai, token);
}

/// <summary>
/// Who reaches a finding at all (spec <c>docs/specs/2026-12-20-findings-design.md</c>, AC18; scenarios TP-027 and TP-028 of
/// <c>docs/test-plans/046-findings.md</c>), over the operations that record, complete, list, note and file it.
/// </summary>
public sealed class FindingIsolationTests : RunStartTest
{
    [Test, Category("AC18"), Category("TP-027")]
    public Task Should_AnswerNotFoundAndChangeNothing_When_ACallerOfAnotherCompanyAsks() => RecAssertHiddenFromAsync(World.Outsider);

    [Test, Category("AC18"), Category("TP-028")]
    public Task Should_AnswerNotFoundAndChangeNothing_When_ACallerHasNoGrantOnTheProject() => RecAssertHiddenFromAsync(World.NoGrant);

    private async Task RecAssertHiddenFromAsync(StackActor stranger)
    {
        await RunStartCutAsync("Refund a card payment");
        var run = await NoraRuns.StartAsync(Release, RecBodies.Start(Payments), Cancellation);
        var file = await VerdictDraftAsync(Nora, "api.log", "text/plain");
        var person = new RecFindingClient(Api, Nora.Token);
        var finding = await person.CreateAsync(
            Release, RecBodies.Record(run.Id, RecBodies.Bug().With("draftIds", new[] { file })), Cancellation);
        var target = new RecTarget(World.Project, Release, run.Id, finding.Id, file, finding.RowVersion);
        var before = await person.GetRawAsync(Release, finding.Id, Cancellation);

        var answers = await RecSweep.AnswersAsync(
            new RecFindingClient(Api, stranger.Token), target, stranger.Id, Cancellation);

        var after = await person.GetRawAsync(Release, finding.Id, Cancellation);
        var listed = await person.ListAsync(World.Project, [], Cancellation);
        var served = await person.FileRawAsync(Release, finding.Id, file, null, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answers, Is.EqualTo(RecSweepAnswers.Every(HttpStatusCode.NotFound)));
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
            Assert.That(after.Content, Is.EqualTo(before.Content));
            Assert.That(listed.Total, Is.EqualTo(1));
            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        });
    }
}
