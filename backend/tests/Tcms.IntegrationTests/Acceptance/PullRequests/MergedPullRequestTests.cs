using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// AC6, AC12, AC13 and AC17 of <c>docs/specs/2026-12-20-cards-follow-pull-requests-design.md</c>: a merge into the default branch finishes the card as a person's
/// drop on In release would, a merge into another branch does not, and Complete's decision table (W-C, W-C2) answers each source and gate with its literal cell.
/// Red on <c>501</c> until B2 serves the delivery route, then on the missing move until B3. Q-12 (rule 4 before rule 5 on a cut release) is planned as stated.
/// </summary>
[TestFixture]
public sealed partial class MergedPullRequestTests : PullRequestTest
{
    [Test, Category("AC4"), Category("AC6"), Category("AC18"), Category("AC20"), Category("TP-036"), Category("TP-037"), Category("TP-052"), Category("TP-043"), Category("TC-PRS-004")]
    public async Task Should_PutTheCardInReviewThenInTheStacksRelease_When_AMembersBranchIsOpenedAndMerged()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Fix Backend login", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var before = await Flow.InReleaseAsync(World.Yard.Backend.OpenRelease);
        var frontendBefore = await Flow.InReleaseAsync(World.Yard.Frontend.OpenRelease);
        var branch = (await Flow.ReadAsync(key)).BranchName;

        await Flow.DeliverAsync(hook, hook.Opened(401, "Fix login", 1) with { Head = branch });
        var openMarks = await Flow.MarksAsync(key);
        var openIssue = await Flow.ReadAsync(key);
        await Flow.DeliverAsync(hook, hook.Merged(401, "Fix login", 2) with { Head = branch });

        var doneMarks = await Flow.MarksAsync(key);
        var doneIssue = await Flow.ReadAsync(key);
        var version = await Pulls.ReleaseVersionAsync(World.Company, doneMarks.ReleaseId!.Value, Cancellation);
        var backendAfter = await Flow.InReleaseAsync(World.Yard.Backend.OpenRelease);
        var frontendAfter = await Flow.InReleaseAsync(World.Yard.Frontend.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That(branch, Is.EqualTo($"{key.ToLowerInvariant()}-fix-backend-login"), "branchName");
            Assert.That(openMarks.StatusName, Is.EqualTo("In review"), "status after opening");
            Assert.That(openIssue.PullRequests.Select(pull => (pull.Repository, pull.Number, pull.State, pull.Title, pull.AuthorLogin)),
                Is.EqualTo(new[] { ("acme/yard-api", 401, PullRequestState.OPEN, "Fix login", "milo-gh") }));
            Assert.That(doneIssue.PullRequests.Single().State, Is.EqualTo(PullRequestState.MERGED), "link state");
            Assert.That(doneMarks.StatusName, Is.EqualTo("Done"), "status after the merge");
            Assert.That(doneMarks.StackId, Is.EqualTo(World.Yard.Backend.Id), "stack");
            Assert.That(version, Is.EqualTo("1.1.0"), "release");
            Assert.That(doneMarks.IncludedAt, Is.EqualTo(TargetNow), "release_included_at");
            Assert.That(backendAfter, Is.EqualTo(before + 1), "Backend 1.1.0 count");
            Assert.That(frontendAfter, Is.EqualTo(frontendBefore), "Frontend 2.0.0 count");
            Assert.That(doneIssue.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }

    [Test, Category("AC5"), Category("AC6"), Category("TP-045"), Category("TP-046"), Category("TC-PRS-005")]
    public async Task Should_WalkTheCardThroughWorkingInReviewWorkingInReviewAndDone_When_ADraftIsReadiedDraftedAgainAndMerged()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        var before = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        var statuses = new List<string>();

        await Flow.DeliverAsync(hook, hook.Draft(501, $"{key} a", 1));
        statuses.Add((await Flow.MarksAsync(key)).StatusName);
        await Flow.DeliverAsync(hook, hook.Ready(501, $"{key} a", 2));
        statuses.Add((await Flow.MarksAsync(key)).StatusName);
        await Flow.DeliverAsync(hook, hook.ToDraft(501, $"{key} a", 3));
        statuses.Add((await Flow.MarksAsync(key)).StatusName);
        await Flow.DeliverAsync(hook, hook.Ready(501, $"{key} a", 4));
        statuses.Add((await Flow.MarksAsync(key)).StatusName);
        await Flow.DeliverAsync(hook, hook.Merged(501, $"{key} a", 5));

        var done = await Flow.MarksAsync(key);
        var after = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That(statuses, Is.EqualTo(new[] { "Working", "In review", "Working", "In review" }));
            Assert.That(done.StatusName, Is.EqualTo("Done"), "status after the merge");
            Assert.That(done.StackId, Is.EqualTo(solo.Main.Id), "stack Main set");
            Assert.That(done.ReleaseId, Is.EqualTo(solo.Main.OpenRelease), "release Main 1.0.0");
            Assert.That(after, Is.EqualTo(before + 1), "Main 1.0.0 count");
        });
    }

    [Test, Category("AC10"), Category("AC6"), Category("TP-072"), Category("TC-PRS-006")]
    public async Task Should_WalkTheCardOutAndBackIn_When_APullRequestIsClosedReopenedAndMerged()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        var steps = new List<(string Status, string State, bool Released)>();

        await Flow.DeliverAsync(hook, hook.Opened(601, $"{key} try", 1));
        steps.Add(await StepAsync(key));
        await Flow.DeliverAsync(hook, hook.Closed(601, $"{key} try", 2));
        steps.Add(await StepAsync(key));
        await Flow.DeliverAsync(hook, hook.Reopened(601, $"{key} try", 3));
        steps.Add(await StepAsync(key));
        await Flow.DeliverAsync(hook, hook.Merged(601, $"{key} try", 4));
        steps.Add(await StepAsync(key));

        Assert.That(
            steps,
            Is.EqualTo(new[] { ("In review", "OPEN", false), ("Working", "CLOSED", false), ("In review", "OPEN", false), ("Done", "MERGED", true) }));
    }

    [Test, Category("AC6"), Category("AC13"), Category("TP-056"), Category("TP-099"), Category("TC-PRS-076")]
    public async Task Should_LeaveWhatAPersonsDropLeaves_When_AMergeFinishesTheCard()
    {
        var merged = await Stage.CardAsync(World.Yard, IssueStatusRole.IN_REVIEW, "Card 076-1", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var dropped = await Stage.CardAsync(World.Yard, IssueStatusRole.IN_REVIEW, "Card 076-2", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var before = await Flow.InReleaseAsync(World.Yard.Backend.OpenRelease);
        await Flow.DeliverAsync(hook, hook.Opened(7601, $"{merged} x", 1));

        await Flow.DeliverAsync(hook, hook.Merged(7601, $"{merged} x", 2));
        await Flow.PersonDropsIntoReleaseAsync(World.Yard, dropped, World.Yard.Backend);

        var mergedMarks = await Flow.MarksAsync(merged);
        var droppedMarks = await Flow.MarksAsync(dropped);
        var after = await Flow.InReleaseAsync(World.Yard.Backend.OpenRelease);
        var mergedActions = await BoardRows.ActionsAboutAsync(World.Company, await TrackerRows.IssueIdAsync(World.Company, merged, Cancellation), Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                (mergedMarks.StatusName, mergedMarks.StackId, mergedMarks.ReleaseId, mergedMarks.IncludedAt is not null, mergedMarks.BlockedAt),
                Is.EqualTo((droppedMarks.StatusName, droppedMarks.StackId, droppedMarks.ReleaseId, droppedMarks.IncludedAt is not null, droppedMarks.BlockedAt)),
                "the two cards end alike");
            Assert.That(mergedMarks.StatusName, Is.EqualTo("Done"), "status");
            Assert.That(after, Is.EqualTo(before + 2), "Backend count");
            Assert.That(mergedActions, Does.Contain("issue.moved"), "the history names the move (OQ11: action name)");
        });
    }

    [Test, Category("AC6"), Category("AC11"), Category("TP-055"), Category("TC-PRS-038")]
    public async Task Should_LeaveAnEpicADoneIssueAndAWontDoIssueAlone_When_TheyAreNamedAndMerged()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var epic = await Stage.CardAsync(solo, IssueStatusRole.TO_DO, "E0", null, Placement.None, null, "Epic");
        var done = await Stage.CardAsync(solo, IssueStatusRole.DONE, "D-R", solo.Main, Placement.Included, World.Member.Id);
        var wontDoStatus = await Stage.AddWontDoAsync(solo);
        var wontDo = await Flow.TaskInAsync(solo, "Won't do", "WD");
        var before = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        var title = $"{epic} {done} {wontDo}";

        await Flow.DeliverAsync(hook, hook.Opened(3801, title, 1));
        var epicOpened = await Flow.MarksAsync(epic);
        await Flow.DeliverAsync(hook, hook.Merged(3801, title, 2));

        var epicMarks = await Flow.MarksAsync(epic);
        var doneMarks = await Flow.MarksAsync(done);
        var wontDoMarks = await Flow.MarksAsync(wontDo);
        var epicIssue = await Flow.ReadAsync(epic);
        var after = await Flow.InReleaseAsync(solo.Main.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That(wontDoStatus, Is.Not.EqualTo(Guid.Empty));
            Assert.That(epicOpened.StatusName, Is.EqualTo("To do"), "epic after opening");
            Assert.That(epicMarks.StatusName, Is.EqualTo("To do"), "epic after merging");
            Assert.That(epicIssue.PullRequests.Select(pull => pull.Number), Is.EqualTo(new[] { 3801 }), "the epic lists the pull request");
            Assert.That(doneMarks.StatusName, Is.EqualTo("Done"), "Done issue");
            Assert.That(doneMarks.ReleaseId, Is.EqualTo(solo.Main.OpenRelease), "Done issue's release");
            Assert.That(wontDoMarks.StatusName, Is.EqualTo("Won't do"), "Won't do issue");
            Assert.That(after, Is.EqualTo(before), "release count");
            Assert.That(epicIssue.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }

    [TestCase(3901, "develop", "acme/yard-dev", "Done", "1.1.0", "develop")]
    [TestCase(3902, "main", "acme/yard-dev", "In review", null, "main")]
    [TestCase(3903, "Develop", "acme/yard-dev", "In review", null, "Develop")]
    [Category("AC6"), Category("AC12"), Category("TP-053"), Category("TC-PRS-039")]
    public async Task Should_CompleteOnlyAMergeIntoTheProductsDefaultBranch_When_TheDefaultIsDevelop(
        int number, string baseBranch, string repository, string status, string? version, string linkBase)
    {
        var hook = await Flow.ConnectAsync(World.Yard, repository, World.Yard.Backend.Id);
        await Flow.SetDefaultBranchAsync(hook, "develop");
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Card 039", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        await Flow.DeliverAsync(hook, hook.Opened(number, $"{key} x", 1));

        await Flow.DeliverAsync(hook, hook.MergedInto(baseBranch, number, $"{key} x", 2));

        var marks = await Flow.MarksAsync(key);
        var link = (await Flow.LinksAsync(key)).Single();
        var released = await Flow.VersionOfAsync(marks.ReleaseId);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo(status), "status");
            Assert.That(released, Is.EqualTo(version), "release");
            Assert.That(link.BaseBranch, Is.EqualTo(linkBase), "base_branch");
        });
    }

    [Test, Category("AC6"), Category("AC12"), Category("TP-053"), Category("TC-PRS-039")]
    public async Task Should_CompleteWithTheProductsDefaultOverThePayloadsOne_When_TheyDisagree()
    {
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-dev", World.Yard.Backend.Id);
        await Flow.SetDefaultBranchAsync(hook, "develop");
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Card 039-4", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        await Flow.DeliverAsync(hook, hook.Opened(3904, $"{key} x", 1));

        await Flow.DeliverAsync(hook, hook.MergedInto("develop", 3904, $"{key} x", 2) with { DefaultBranchSaid = "main" });

        var marks = await Flow.MarksAsync(key);
        Assert.That(marks.StatusName, Is.EqualTo("Done"), "the product's default branch wins");
    }

    [Test, Category("AC12"), Category("TP-054"), Category("TC-PRS-040")]
    public async Task Should_LeaveTheCardInReviewAndShowTheBranch_When_AMergeGoesIntoAnotherBranch()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(4001, $"{key} x", 1));

        await Flow.DeliverAsync(hook, hook.MergedInto("release/2", 4001, $"{key} x", 2));

        var marks = await Flow.MarksAsync(key);
        var issue = await Flow.ReadAsync(key);
        var shown = issue.PullRequests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo("In review"), "status");
            Assert.That(marks.ReleaseId, Is.Null, "release");
            Assert.That(issue.MergeWaiting, Is.Null, "mergeWaiting");
            Assert.That((shown.BaseBranch, shown.IntoDefaultBranch, shown.State), Is.EqualTo(("release/2", false, PullRequestState.MERGED)));
        });
    }

    [Test, Category("AC17"), Category("TP-060"), Category("TC-PRS-058")]
    public async Task Should_ReturnTheCardToDoneInTheSameCutRelease_When_ItWasMovedBackAndMerged()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var hook = await Flow.ConnectAsync(cold, "acme/cold");
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.WORKING, "C-W", false);
        await Flow.DeliverAsync(hook, hook.Opened(5801, $"{key} x", 1));
        var cutCount = await Flow.InReleaseAsync(cold.CutRelease!.Value);

        await Flow.DeliverAsync(hook, hook.Merged(5801, $"{key} x", 2));

        var marks = await Flow.MarksAsync(key);
        var cutAfter = await Flow.InReleaseAsync(cold.CutRelease!.Value);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo("Done"), "status");
            Assert.That(marks.ReleaseId, Is.EqualTo(cold.CutRelease), "the same cut release");
            Assert.That(cutAfter, Is.EqualTo(cutCount), "no new membership");
        });
    }

    [Test, Category("AC17"), Category("TP-060"), Category("TC-PRS-058")]
    public async Task Should_ReturnTheCardToDoneInTheSameClosedRelease_When_ItWasMovedBackAndMerged()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var hook = await Flow.ConnectAsync(cold, "acme/cold");
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.WORKING, "K-W", true);
        await Flow.DeliverAsync(hook, hook.Opened(5802, $"{key} x", 1));
        var closedCount = await Flow.InReleaseAsync(cold.ClosedRelease!.Value);

        await Flow.DeliverAsync(hook, hook.Merged(5802, $"{key} x", 2));

        var marks = await Flow.MarksAsync(key);
        var closedAfter = await Flow.InReleaseAsync(cold.ClosedRelease!.Value);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo("Done"), "status");
            Assert.That(marks.ReleaseId, Is.EqualTo(cold.ClosedRelease), "the same closed release");
            Assert.That(closedAfter, Is.EqualTo(closedCount), "no new membership");
        });
    }

    [Test, Category("AC17"), Category("AC11"), Category("TP-061"), Category("TC-PRS-059")]
    public async Task Should_OnlyListTheFollowUp_When_AnIssueDoneInACutReleaseIsNamedByAMergedPullRequest()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var hook = await Flow.ConnectAsync(cold, "acme/cold");
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.DONE, "Done in cut", false);
        var before = await Flow.MarksAsync(key);

        await Flow.DeliverAsync(hook, hook.Opened(5901, $"{key} x", 1));
        await Flow.DeliverAsync(hook, hook.Merged(5901, $"{key} x", 2));

        var after = await Flow.MarksAsync(key);
        var issue = await Flow.ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(issue.PullRequests.Select(pull => pull.Number), Is.EqualTo(new[] { 5901 }), "listed");
            Assert.That((after.StatusName, after.ReleaseId, after.IncludedAt), Is.EqualTo((before.StatusName, before.ReleaseId, before.IncludedAt)), "marks");
            Assert.That(issue.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }

    [Test, Category("AC6"), Category("TP-064"), Category("TP-065"), Category("TC-PRS-100")]
    public async Task Should_FindDoneByItsRoleAndCountEachMerge_When_DoneWasRenamedAndTwoBackendIssuesAndOneFrontendIssueMerge()
    {
        var yard = World.Yard;
        await Seed.RenameIssueStatusAsync(World.Company, yard.Id, "Done", "Shipped", Cancellation);
        var backendOne = await Stage.CardAsync(yard, IssueStatusRole.IN_REVIEW, "B1", yard.Backend, Placement.Tagged, World.Member.Id);
        var backendTwo = await Stage.CardAsync(yard, IssueStatusRole.IN_REVIEW, "B2", yard.Backend, Placement.Tagged, World.Member.Id);
        var frontend = await Stage.CardAsync(yard, IssueStatusRole.IN_REVIEW, "F1", yard.Frontend, Placement.Tagged, World.Member.Id);
        var hook = await Flow.ConnectAsync(yard, "acme/yard-api");
        var backendBefore = await Flow.InReleaseAsync(yard.Backend.OpenRelease);
        var frontendBefore = await Flow.InReleaseAsync(yard.Frontend.OpenRelease);

        await Flow.DeliverAsync(hook, hook.Merged(10001, $"{backendOne} x", 1));
        var backendAfterOne = await Flow.InReleaseAsync(yard.Backend.OpenRelease);
        await Flow.DeliverAsync(hook, hook.Merged(10002, $"{backendTwo} x", 2));
        var backendAfterTwo = await Flow.InReleaseAsync(yard.Backend.OpenRelease);
        await Flow.DeliverAsync(hook, hook.Merged(10003, $"{frontend} x", 3));

        var statuses = new[] { await Flow.MarksAsync(backendOne), await Flow.MarksAsync(backendTwo), await Flow.MarksAsync(frontend) };
        var frontendAfter = await Flow.InReleaseAsync(yard.Frontend.OpenRelease);
        Assert.Multiple(() =>
        {
            Assert.That(statuses.Select(marks => marks.StatusName), Is.All.EqualTo("Shipped"), "status by role");
            Assert.That(backendAfterOne, Is.EqualTo(backendBefore + 1), "Backend after the first");
            Assert.That(backendAfterTwo, Is.EqualTo(backendBefore + 2), "Backend after the second");
            Assert.That(frontendAfter, Is.EqualTo(frontendBefore + 1), "Frontend");
        });
    }

    private async Task<(string Status, string State, bool Released)> StepAsync(string key)
    {
        var marks = await Flow.MarksAsync(key);
        var link = (await Flow.LinksAsync(key)).Single();
        return (marks.StatusName, link.State, marks.ReleaseId is not null);
    }
}
