using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// AC9, AC10, AC11 and AC19 of <c>docs/specs/2026-12-20-cards-follow-pull-requests-design.md</c>: an issue several pull requests name is finished by the last merge,
/// goes back only when none is left ready, ignores a repeat, an older event and a person's move, and a fork's open pull request never holds another back.
/// W-S3 to W-S8 are the grid file. Red on <c>501</c> until B2 serves the delivery route, then on the missing move until B3. TC-PRS-079 (a handler that fails once) is
/// unverified: the handler type does not exist before B3 and no fault seam can be built over it (plan D16). Q-6, Q-7 and Q-11 are planned as stated.
/// </summary>
[TestFixture]
public sealed partial class SeveralPullRequestTests : PullRequestTest
{
    [Test, Category("AC9"), Category("TP-068"), Category("TC-PRS-041")]
    public async Task Should_HoldTheFirstMergeAndCompleteOnTheSecond_When_TwoDeliveringPullRequestsAreOpen()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        var before = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        await Flow.DeliverAsync(hook, hook.Opened(4101, $"{key} a", 1));
        await Flow.DeliverAsync(hook, hook.Opened(4102, $"{key} b", 2));

        await Flow.DeliverAsync(hook, hook.Merged(4101, $"{key} a", 3));
        var held = await Flow.MarksAsync(key);
        var heldLinks = await Flow.LinksAsync(key);
        await Flow.DeliverAsync(hook, hook.Merged(4102, $"{key} b", 4));

        var done = await Flow.MarksAsync(key);
        var doneLinks = await Flow.LinksAsync(key);
        var after = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That(held.StatusName, Is.EqualTo("In review"), "status after the first merge");
            Assert.That(held.ReleaseId, Is.Null, "release after the first merge");
            Assert.That(heldLinks.Single(link => link.Number == 4101).MergeHeld, Is.True, "merge_held on #4101");
            Assert.That(done.StatusName, Is.EqualTo("Done"), "status after the second merge");
            Assert.That(done.ReleaseId, Is.EqualTo(solo.Main.OpenRelease), "release after the second merge");
            Assert.That(after, Is.EqualTo(before + 1), "Main 1.0.0 count");
            Assert.That(doneLinks.Select(link => link.MergeHeld), Is.All.False, "merge_held cleared");
        });
    }

    [Test, Category("AC9"), Category("TP-069"), Category("TC-PRS-042")]
    public async Task Should_CompleteWhenTheDraftIsMerged_When_ADraftHoldsTheFirstMerge()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4201, $"{key} a", 1));
        await Flow.DeliverAsync(hook, hook.Draft(4202, $"{key} b", 2));

        await Flow.DeliverAsync(hook, hook.Merged(4201, $"{key} a", 3));
        var held = await Flow.MarksAsync(key);
        await Flow.DeliverAsync(hook, hook.Merged(4202, $"{key} b", 4));

        var done = await Flow.MarksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(held.StatusName, Is.EqualTo("In review"), "held while the draft is open");
            Assert.That(done.StatusName, Is.EqualTo("Done"), "after the draft is merged");
            Assert.That(done.ReleaseId, Is.EqualTo(solo.Main.OpenRelease), "release");
        });
    }

    [Test, Category("AC9"), Category("TP-069"), Category("TC-PRS-042")]
    public async Task Should_CompleteWhenTheDraftIsClosedUnmerged_When_ADraftHoldsTheFirstMerge()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4203, $"{key} a", 1));
        await Flow.DeliverAsync(hook, hook.Draft(4204, $"{key} b", 2));

        await Flow.DeliverAsync(hook, hook.Merged(4203, $"{key} a", 3));
        var held = await Flow.MarksAsync(key);
        await Flow.DeliverAsync(hook, hook.Closed(4204, $"{key} b", 4));

        var done = await Flow.MarksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(held.StatusName, Is.EqualTo("In review"), "held while the draft is open");
            Assert.That(done.StatusName, Is.EqualTo("Done"), "after the draft is closed");
            Assert.That(done.ReleaseId, Is.EqualTo(solo.Main.OpenRelease), "release");
        });
    }

    [Test, Category("AC9"), Category("AC12"), Category("TP-070"), Category("TC-PRS-043")]
    public async Task Should_CompleteAHeldMerge_When_TheOtherPullRequestMergesElsewhere()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4301, $"{key} a", 1));
        await Flow.DeliverAsync(hook, hook.Opened(4302, $"{key} b", 2));
        await Flow.DeliverAsync(hook, hook.Merged(4301, $"{key} a", 3));

        await Flow.DeliverAsync(hook, hook.MergedInto("release/2", 4302, $"{key} b", 4));

        var marks = await Flow.MarksAsync(key);
        Assert.That(marks.StatusName, Is.EqualTo("Done"), "a held merge completes when none is open");
    }

    [Test, Category("AC12"), Category("TP-070"), Category("TC-PRS-043")]
    public async Task Should_DoNothing_When_TheOnlyPullRequestMergesElsewhere()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4303, $"{key} a", 1));

        await Flow.DeliverAsync(hook, hook.MergedInto("release/2", 4303, $"{key} a", 2));

        var marks = await Flow.MarksAsync(key);
        Assert.That(marks.StatusName, Is.EqualTo("In review"), "a merge elsewhere finishes nothing");
    }

    [Test, Category("AC9"), Category("TP-071"), Category("TC-PRS-044")]
    public async Task Should_NotFinishTheCardAgain_When_ItWasFinishedMovedBackAndALaterPullRequestIsClosed()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4401, $"{key} a", 1));
        await Flow.DeliverAsync(hook, hook.Merged(4401, $"{key} a", 2));
        await Flow.PersonMovesAsync(solo, key, "Working");
        await Flow.PersonTargetsAsync(key, solo.Main);
        var released = await Flow.InReleaseAsync(solo.Main.OpenRelease);

        await Flow.DeliverAsync(hook, hook.Opened(4402, $"{key} b", 3));
        var reopened = await Flow.MarksAsync(key);
        await Flow.DeliverAsync(hook, hook.Closed(4402, $"{key} b", 4));

        var marks = await Flow.MarksAsync(key);
        var links = await Flow.LinksAsync(key);
        var after = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That(reopened.StatusName, Is.EqualTo("In review"), "status with the new pull request open");
            Assert.That(marks.StatusName, Is.EqualTo("Working"), "status after the new pull request closes");
            Assert.That(after, Is.EqualTo(released), "release count: the earlier merge is not replayed");
            Assert.That(links.Select(link => link.MergeHeld), Is.All.False, "merge_held anywhere on the issue");
        });
    }

    [Test, Category("AC9"), Category("AC10"), Category("TP-073"), Category("TC-PRS-045")]
    public async Task Should_ReturnTheCardOnlyWhenTheLastReadyPullRequestCloses_When_TwoAreReady()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4501, $"{key} a", 1));
        await Flow.DeliverAsync(hook, hook.Opened(4502, $"{key} b", 2));

        await Flow.DeliverAsync(hook, hook.Closed(4501, $"{key} a", 3));
        var afterFirst = await Flow.MarksAsync(key);
        await Flow.DeliverAsync(hook, hook.Closed(4502, $"{key} b", 4));

        var afterSecond = await Flow.MarksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(afterFirst.StatusName, Is.EqualTo("In review"), "after closing one of two");
            Assert.That(afterSecond.StatusName, Is.EqualTo("Working"), "after closing the last");
        });
    }

    [Test, Category("AC10"), Category("TP-075"), Category("TC-PRS-046")]
    public async Task Should_ReturnTheCardAndRemoveTheLink_When_TheKeyIsEditedOutAndRelinkWhenPutBack()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4601, $"{key} a", 1));

        await Flow.DeliverAsync(hook, hook.Edited(4601, "no key", 2));
        var out1 = await Flow.MarksAsync(key);
        var outIssue = await Flow.ReadAsync(key);
        await Flow.DeliverAsync(hook, hook.Edited(4601, $"{key} back", 3));

        var back = await Flow.MarksAsync(key);
        var backIssue = await Flow.ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(outIssue.PullRequests, Is.Empty, "listed after the key is edited out");
            Assert.That(out1.StatusName, Is.EqualTo("Working"), "status after the key is edited out");
            Assert.That(backIssue.PullRequests.Select(pull => pull.Number), Is.EqualTo(new[] { 4601 }), "listed after the key is put back");
            Assert.That(back.StatusName, Is.EqualTo("In review"), "status after the key is put back");
        });
    }

    [Test, Category("AC10"), Category("TP-076"), Category("TC-PRS-047")]
    public async Task Should_KeepTheMergedLink_When_TheKeyIsEditedOutOfAMergedPullRequest()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4701, $"{key} a", 1));
        await Flow.DeliverAsync(hook, hook.Merged(4701, $"{key} a", 2));

        await Flow.DeliverAsync(hook, hook.Edited(4701, "no key", 3));

        var marks = await Flow.MarksAsync(key);
        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(links.Select(link => (link.Number, link.State)), Is.EqualTo(new[] { (4701, "MERGED") }), "the merged link stays");
            Assert.That(marks.StatusName, Is.EqualTo("Done"), "status");
        });
    }

    [Test, Category("AC10"), Category("TP-077"), Category("TC-PRS-048"), Category("Q-7"), Category("OQ8")]
    public async Task Should_TakeTheDeliveryAwayButKeepTheListing_When_AnEditTurnsAKeyIntoAMention()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4801, $"{key} a", 1));

        await Flow.DeliverAsync(hook, hook.Edited(4801, "no key", 2) with { Description = $"see {key}" });

        var marks = await Flow.MarksAsync(key);
        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(links.Select(link => link.Delivers), Is.EqualTo(new[] { false }), "delivers");
            Assert.That(marks.StatusName, Is.EqualTo("Working"), "status");
        });
    }

    [TestCase("D-R", GridChange.Opened)]
    [TestCase("D-R", GridChange.Reopened)]
    [TestCase("D-R", GridChange.ReadyForReview)]
    [TestCase("D-R", GridChange.ToDraft)]
    [TestCase("D-R", GridChange.Closed)]
    [TestCase("D-R", GridChange.EditedKeyOut)]
    [TestCase("WD", GridChange.Opened)]
    [TestCase("WD", GridChange.Reopened)]
    [TestCase("WD", GridChange.ReadyForReview)]
    [TestCase("WD", GridChange.ToDraft)]
    [TestCase("WD", GridChange.Closed)]
    [TestCase("WD", GridChange.EditedKeyOut)]
    [Category("AC11"), Category("TP-078"), Category("TC-PRS-049")]
    public async Task Should_LeaveADoneOrWontDoIssueWhereItIs_When_AnyChangeArrives(string kind, GridChange change)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Scenes.OutOfReachAsync(solo, kind);
        var before = await Flow.MarksAsync(key);
        var countBefore = await Flow.InReleaseAsync(solo.Main.OpenRelease);

        await Flow.DeliverAsync(hook, ScenarioFlow.ChangeOf(hook, change, key, 4901, 1));

        var after = await Flow.MarksAsync(key);
        var issue = await Flow.ReadAsync(key);
        var countAfter = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That((after.StatusName, after.ReleaseId, after.IncludedAt), Is.EqualTo((before.StatusName, before.ReleaseId, before.IncludedAt)), "status, release, stamp");
            Assert.That(countAfter, Is.EqualTo(countBefore), "release count");
            Assert.That(issue.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }

    [Test, Category("AC11"), Category("AC6"), Category("TP-079"), Category("TP-063"), Category("TC-PRS-050")]
    public async Task Should_WriteOneLinkOneMoveAndOneMembership_When_EachDeliveryIsRepeatedThreeTimes()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        var issueId = await TrackerRows.IssueIdAsync(World.Company, key, Cancellation);
        var actionsBefore = await BoardRows.ActionsAboutAsync(World.Company, issueId, Cancellation);
        var countBefore = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        var opened = hook.Opened(5001, $"{key} a", 1);
        var merged = hook.Merged(5001, $"{key} a", 2);

        await Flow.DeliverAllAsync(hook, opened, opened, opened, merged, merged, merged);

        var marks = await Flow.MarksAsync(key);
        var links = await Flow.LinksAsync(key);
        var actionsAfter = await BoardRows.ActionsAboutAsync(World.Company, issueId, Cancellation);
        var countAfter = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That(links, Has.Count.EqualTo(1), "links");
            Assert.That(marks.StatusName, Is.EqualTo("Done"), "status");
            Assert.That(countAfter, Is.EqualTo(countBefore + 1), "release count");
            Assert.That(actionsAfter, Has.Count.EqualTo(actionsBefore.Count + 2), "audit rows about the issue: one move to In review, one to Done");
        });
    }

    [Test, Category("AC11"), Category("TP-080"), Category("TC-PRS-051")]
    public async Task Should_KeepAPersonsMove_When_ARedeliveryATypoEditAndAPushArrive()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(5101, $"{key} typo", 1));
        await Flow.PersonMovesAsync(solo, key, "Working");

        await Flow.DeliverAsync(hook, hook.Opened(5101, $"{key} typo", 1));
        await Flow.DeliverAsync(hook, hook.Edited(5101, $"{key} typo fixed", 2));
        await Flow.SendAsync(hook, new PullRequestPayload("synchronize", 5101, "acme/solo", Stamp.At(3)) { Title = $"{key} typo fixed" });
        await Flow.DrainAsync(hook);

        var marks = await Flow.MarksAsync(key);
        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo("Working"), "status");
            Assert.That(links.Select(link => link.Title), Is.EqualTo(new[] { $"{key} typo fixed" }), "link title");
        });
    }

    [Test, Category("AC11"), Category("TP-081"), Category("TC-PRS-052")]
    public async Task Should_IgnoreOlderTreatEqualAsARepeatAndApplyNewer_When_OpenedFollowsAClosedAtTen()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Closed(5201, $"{key} a", 10));

        await Flow.DeliverAsync(hook, hook.Opened(5201, $"{key} a", 10) with { UpdatedAt = Stamp.At(10).AddSeconds(-1) });
        var older = (await Flow.LinksAsync(key)).Single();
        await Flow.DeliverAsync(hook, hook.Opened(5201, $"{key} a", 10));
        var equal = (await Flow.LinksAsync(key)).Single();
        await Flow.DeliverAsync(hook, hook.Opened(5201, $"{key} a", 10) with { UpdatedAt = Stamp.At(10).AddSeconds(1) });

        var newer = (await Flow.LinksAsync(key)).Single();
        var marks = await Flow.MarksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(older.State, Is.EqualTo("CLOSED"), "09:09:59 is older");
            Assert.That(equal.State, Is.EqualTo("CLOSED"), "09:10:00 is a repeat of the state stored");
            Assert.That(newer.State, Is.EqualTo("OPEN"), "09:10:01 applies");
            Assert.That(marks.StatusName, Is.EqualTo("In review"), "status after the newer one");
        });
    }

    [Test, Category("AC11"), Category("TP-082"), Category("TC-PRS-053")]
    public async Task Should_ChangeNothingNotEvenTheLinksInstant_When_APushAndALabelChangeArrive()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(5301, $"{key} a", 1));
        var pendingBefore = (await Pulls.QueuedAsync(World.Company, Cancellation)).Count;

        await Flow.SendAsync(hook, new PullRequestPayload("synchronize", 5301, "acme/solo", Stamp.At(5)) { Title = $"{key} a" });
        await Flow.SendAsync(hook, new PullRequestPayload("labeled", 5301, "acme/solo", Stamp.At(6)) { Title = $"{key} a" });

        var link = (await Flow.LinksAsync(key)).Single();
        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(queued, Has.Count.EqualTo(pendingBefore), "outbox rows");
            Assert.That(link.GithubUpdatedAt, Is.EqualTo(Stamp.At(1)), "github_updated_at");
        });
    }

    [Test, Category("AC15"), Category("AC11"), Category("TP-097"), Category("TC-PRS-054")]
    public async Task Should_StayInReviewWaiting_When_AMergeIsRedeliveredAfterTheManagerRestoresTheMove()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(5401, $"{key} a", 1));
        await Stage.RemoveMoveAsync(solo, IssueStatusRole.IN_REVIEW, IssueStatusRole.DONE);
        await Flow.DeliverAsync(hook, hook.Merged(5401, $"{key} a", 2));
        await Scenes.RestoreMoveAsync(solo, IssueStatusRole.IN_REVIEW, IssueStatusRole.DONE);

        await Flow.DeliverAsync(hook, hook.Merged(5401, $"{key} a", 2));

        var marks = await Flow.MarksAsync(key);
        var issue = await Flow.ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo("In review"), "status");
            Assert.That(issue.MergeWaiting, Is.EqualTo(MergeWaitingReason.MOVE_NOT_ALLOWED), "mergeWaiting");
        });
    }

    [Test, Category("AC19"), Category("TP-089"), Category("TP-090"), Category("TC-PRS-065")]
    public async Task Should_CompleteAndListTheFork_When_AnOpenForkDoesNotHoldTheMergeBack()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(6501, $"{key} a", 1));
        await Flow.DeliverAsync(hook, hook.Opened(6502, $"{key} b", 2) with { HeadRepository = "milo-gh/solo" });

        await Flow.DeliverAsync(hook, hook.Merged(6501, $"{key} a", 3));

        var marks = await Flow.MarksAsync(key);
        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo("Done"), "status");
            Assert.That(links.Single(link => link.Number == 6502).FromFork, Is.True, "from_fork of #6502");
        });
    }

    [Test, Category("AC9"), Category("AC11"), Category("TP-092"), Category("TC-PRS-080")]
    public async Task Should_FinishEveryIssueOnce_When_TwoLastMergesArriveAtTheSameInstantForTenIssues()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Scenes.TwoLastMergesAsync(solo, hook, 10);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Answers, Is.All.EqualTo(HttpStatusCode.Accepted), "answers");
            Assert.That(outcome.Statuses, Is.All.EqualTo("Done"), "none stays In review with both merges held");
            Assert.That(outcome.Memberships, Is.All.EqualTo(1), "one membership each");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(10), "release count");
        });
    }

    [Test, Category("AC11"), Category("TP-093"), Category("TC-PRS-081")]
    public async Task Should_LeaveTheNewerState_When_AnEditAndACloseOfOnePullRequestArriveAtOnce()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var links = await Scenes.EditedAndClosedAsync(solo, hook, 5);

        Assert.Multiple(() =>
        {
            Assert.That(links.Select(link => link.State), Is.All.EqualTo("CLOSED"), "state");
            Assert.That(links.Select(link => link.UpdatedAt), Is.All.EqualTo(Stamp.At(6)), "github_updated_at");
        });
    }
}
