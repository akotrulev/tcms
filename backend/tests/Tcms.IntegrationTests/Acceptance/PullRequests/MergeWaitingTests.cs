using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// AC14, AC15 and AC16 of <c>docs/specs/2026-12-20-cards-follow-pull-requests-design.md</c>: a merge that cannot finish the card says why, in <c>mergeWaiting</c>, on the
/// issue and on its card, and a person finishes it. Red on <c>501</c> until B2 serves the delivery route, then on the missing move and mark until B3. Q-8 (a card moved
/// back to Working keeps its mark) and Q-12 are planned as stated; the banner and the card's text are the UI's, in plan 038's UI acceptance tests.
/// </summary>
[TestFixture]
public sealed class MergeWaitingTests : PullRequestTest
{
    [Test, Category("AC13"), Category("AC16"), Category("TP-098"), Category("TP-139"), Category("TC-PRS-007")]
    public async Task Should_WaitForAStackAndFinishWhenAPersonPicksOne_When_SeveralStacksAreActiveAndNoneIsNamed()
    {
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var before = await Flow.InReleaseAsync(World.Yard.Frontend.OpenRelease);
        var key = await Flow.TaskInAsync(World.Yard, "To do", "Card 007-1");
        await Flow.DeliverAsync(hook, hook.Opened(701, $"{key} fix", 1));

        await Flow.DeliverAsync(hook, hook.Merged(701, $"{key} fix", 2));
        var waiting = await Flow.MarksAsync(key);
        var waitingIssue = await Flow.ReadAsync(key);
        var card = await Scenes.CardOfAsync(World.Yard, key);
        await Api.Issues(World.Member.Token).UpdateAsync(key, new CaseBody().With("stackId", World.Yard.Frontend.Id), Cancellation);
        var included = await Api.Issues(World.Member.Token).IncludeAsync(key, Cancellation);

        var done = await Flow.MarksAsync(key);
        var after = await Flow.InReleaseAsync(World.Yard.Frontend.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That(waiting.StatusName, Is.EqualTo("In review"), "status while waiting");
            Assert.That(waiting.ReleaseId, Is.Null, "release while waiting");
            Assert.That(waitingIssue.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_STACK), "mergeWaiting");
            Assert.That(waitingIssue.PullRequests.Single().State, Is.EqualTo(PullRequestState.MERGED), "link state");
            Assert.That(card.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_STACK), "the card's mergeWaiting");
            Assert.That(included.MergeWaiting, Is.Null, "mergeWaiting after Add to release");
            Assert.That(done.StatusName, Is.EqualTo("Done"), "status after Add to release");
            Assert.That(done.StackId, Is.EqualTo(World.Yard.Frontend.Id), "stack");
            Assert.That(done.ReleaseId, Is.EqualTo(World.Yard.Frontend.OpenRelease), "release");
            Assert.That(after, Is.EqualTo(before + 1), "Frontend 2.0.0 count");
        });
    }

    [Test, Category("AC14"), Category("AC16"), Category("TP-094"), Category("TP-096"), Category("TC-PRS-008")]
    public async Task Should_WaitForASecondPersonAndRefuseTheAssignee_When_ReviewToCloseIsOn()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var key = await Scenes.WaitingForASecondPersonAsync(solo, hook, 801);

        var waiting = await Flow.MarksAsync(key);
        var waitingIssue = await Flow.ReadAsync(key);
        var assignee = await Api.Issues(World.Member.Token).IncludeRawAsync(key, Cancellation);
        var stillWaiting = await Flow.ReadAsync(key);
        var peer = await Api.Issues(World.Peer.Token).IncludeRawAsync(key, Cancellation);
        var done = await Flow.MarksAsync(key);
        var doneIssue = await Flow.ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(waiting.StatusName, Is.EqualTo("In review"), "status while waiting");
            Assert.That(waiting.ReleaseId, Is.Null, "release while waiting");
            Assert.That(waitingIssue.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_SECOND_PERSON), "mergeWaiting");
            Assert.That(assignee.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), assignee.Content);
            Assert.That(stillWaiting.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_SECOND_PERSON), "mergeWaiting after the refusal");
            Assert.That(peer.StatusCode, Is.EqualTo(HttpStatusCode.OK), peer.Content);
            Assert.That(done.StatusName, Is.EqualTo("Done"), "status after the second person");
            Assert.That(done.ReleaseId, Is.EqualTo(solo.Main.OpenRelease), "release after the second person");
            Assert.That(doneIssue.MergeWaiting, Is.Null, "mergeWaiting after the second person");
        });
    }

    [Test, Category("AC15"), Category("AC16"), Category("TP-097"), Category("TP-104"), Category("TC-PRS-009")]
    public async Task Should_WaitForAMoveAndNotReplayARedelivery_When_TheWorkflowForbidsTheMoveToDone()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Scenes.WaitingForAMoveAsync(solo, hook, 901);
        var waiting = await Flow.ReadAsync(key);
        var waitingMarks = await Flow.MarksAsync(key);
        await Scenes.RestoreMoveAsync(solo, IssueStatusRole.IN_REVIEW, IssueStatusRole.DONE);

        await Flow.DeliverAsync(hook, hook.Merged(901, $"{key} x", 2));
        var redelivered = await Flow.ReadAsync(key);
        var redeliveredMarks = await Flow.MarksAsync(key);
        var dropped = await Flow.MemberDropsAsync(solo, key, IssueStatusRole.DONE);

        var done = await Flow.MarksAsync(key);
        var doneIssue = await Flow.ReadAsync(key);
        var audit = await Pulls.AuditAsync(World.Company, solo.Id, Cancellation);
        var refusals = audit.Where(entry => entry.Action == "issue.merge_waiting").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(waiting.MergeWaiting, Is.EqualTo(MergeWaitingReason.MOVE_NOT_ALLOWED), "mergeWaiting");
            Assert.That(waitingMarks.StatusName, Is.EqualTo("In review"), "status while waiting");
            Assert.That(refusals.Select(entry => entry.Changes), Has.One.Contain("MOVE_NOT_ALLOWED"), "issue.merge_waiting names the reason");
            Assert.That(redelivered.MergeWaiting, Is.EqualTo(MergeWaitingReason.MOVE_NOT_ALLOWED), "a redelivery acts on nothing");
            Assert.That(redeliveredMarks.StatusName, Is.EqualTo("In review"), "status after the redelivery");
            Assert.That(dropped.StatusCode, Is.EqualTo(HttpStatusCode.OK), dropped.Content);
            Assert.That(done.StatusName, Is.EqualTo("Done"), "status after the person's drop");
            Assert.That(done.ReleaseId, Is.EqualTo(solo.Main.OpenRelease), "release after the person's drop");
            Assert.That(doneIssue.MergeWaiting, Is.Null, "mergeWaiting after the person's drop");
        });
    }

    [TestCase("dropped on In release with a stack")]
    [TestCase("added to the release after picking a stack")]
    [TestCase("transitioned to Won't do")]
    [TestCase("a new pull request opens")]
    [TestCase("a pull request is reopened")]
    [TestCase("a draft opens")]
    [Category("AC16"), Category("TP-100"), Category("TP-101"), Category("TC-PRS-055")]
    public async Task Should_ClearTheMark_When_TheCardIsFinishedOrAPullRequestIsDeliveredAgain(string path)
    {
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var key = await Scenes.WaitingForAStackAsync(hook, 5501);
        var before = await Flow.ReadAsync(key);

        await Scenes.ClearWaitingAsync(path, hook, key);

        var after = await Flow.ReadAsync(key);
        var card = await Scenes.CardOfAsync(World.Yard, key);
        Assert.Multiple(() =>
        {
            Assert.That(before.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_STACK), "mergeWaiting before");
            Assert.That(after.MergeWaiting, Is.Null, $"mergeWaiting after: {path}");
            Assert.That(card.MergeWaiting, Is.Null, $"the card's mergeWaiting after: {path}");
        });
    }

    [Test, Category("AC16"), Category("TP-102"), Category("TC-PRS-056"), Category("Q-8"), Category("OQ10")]
    public async Task Should_KeepTheMark_When_AWaitingCardIsMovedBackToWorking()
    {
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var key = await Scenes.WaitingForAStackAsync(hook, 5601);

        var moved = await Flow.MemberDropsAsync(World.Yard, key, IssueStatusRole.WORKING);

        var issue = await Flow.ReadAsync(key);
        var marks = await Flow.MarksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.OK), moved.Content);
            Assert.That(marks.StatusName, Is.EqualTo("Working"), "status");
            Assert.That(issue.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_STACK), "the spec lists only the clearing paths");
        });
    }

    [Test, Category("AC16"), Category("TP-107"), Category("TC-PRS-057")]
    public async Task Should_KeepWaiting_When_TheTitleIsEditedACommentIsAddedAndTheMergeIsRedelivered()
    {
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var key = await Scenes.WaitingForAStackAsync(hook, 5701);
        var issues = Api.Issues(World.Member.Token);

        await issues.UpdateAsync(key, new CaseBody().With("title", "Waiting card, retitled"), Cancellation);
        await issues.CommentAsync(key, "still waiting", Cancellation);
        await Flow.DeliverAsync(hook, hook.Merged(5701, $"{key} x", 2));

        var issue = await Flow.ReadAsync(key);
        Assert.That(issue.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_STACK));
    }

    [Test, Category("AC18"), Category("AC16"), Category("TP-110"), Category("TP-104"), Category("TP-156"), Category("TC-PRS-063")]
    public async Task Should_RecordTheWaitWithNoPersonAsActor_When_AMergeWaits()
    {
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var key = await Flow.TaskInAsync(World.Yard, "To do", "Audit card");
        var before = (await Pulls.AuditAsync(World.Company, World.Yard.Id, Cancellation)).Count;

        await Flow.DeliverAsync(hook, hook.Opened(6301, $"{key} x", 1));
        await Flow.DeliverAsync(hook, hook.Merged(6301, $"{key} x", 2));

        var entries = (await Pulls.AuditAsync(World.Company, World.Yard.Id, Cancellation)).Skip(before).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(entries.Select(entry => entry.Action), Does.Contain("issue.merge_waiting"), "the wait is recorded");
            Assert.That(entries.Single(entry => entry.Action == "issue.merge_waiting").Changes, Does.Contain("NEEDS_STACK"), "with its reason");
            Assert.That(entries.Select(entry => entry.ActorUserId), Is.All.Null, "actor_user_id");
            Assert.That(entries.Select(entry => entry.ActorTokenId), Is.All.Null, "actor_token_id");
        });
    }

    [Test, Category("AC16"), Category("AC18"), Category("TP-140"), Category("TP-115"), Category("TP-103"), Category("TC-PRS-073")]
    public async Task Should_ShowTheSameWaitOnTheCardAndOnTheIssue_When_ACardIsWaitingAndAnotherIsBlockedToo()
    {
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var waiting = await Scenes.WaitingForAStackAsync(hook, 7301, "Stack card");
        var both = await Scenes.WaitingForAStackAsync(hook, 7302, "Stack and block card");
        await Stage.MarkBlockedAsync(both);

        var waitingCard = await Scenes.CardOfAsync(World.Yard, waiting);
        var bothCard = await Scenes.CardOfAsync(World.Yard, both);
        var waitingIssue = await Flow.ReadAsync(waiting);
        Assert.Multiple(() =>
        {
            Assert.That(waitingCard.MergeWaiting, Is.EqualTo(waitingIssue.MergeWaiting), "card against issue");
            Assert.That(waitingCard.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_STACK));
            Assert.That(bothCard.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_STACK), "the blocked card also waits");
            Assert.That(bothCard.Blocked, Is.Not.Null, "the blocked card is still blocked");
        });
    }
}
