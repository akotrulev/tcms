using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// AC4, AC5, AC7 and AC8 of <c>docs/specs/2026-12-20-cards-follow-pull-requests-design.md</c>: an opened or readied pull request that names an issue puts it In review,
/// a draft puts it to Working, and only a key that is a whole reference, in the title, the head branch or after a closing word, delivers. W-S1 and W-S2 are the
/// grid files. Red on <c>501</c> until B2 serves the delivery route, then on the missing move until B3. Q-3 (an underscore is no delimiter), Q-7 and Q-10 are
/// planned as the cases state them.
/// </summary>
[TestFixture]
public sealed partial class OpenedPullRequestTests : PullRequestTest
{
    [TestCase("DRAFT", "DRAFT")]
    [TestCase("OPEN", "OPEN")]
    [TestCase("CLOSED", "CLOSED")]
    [TestCase("MERGED", "MERGED")]
    [Category("AC4"), Category("AC5"), Category("AC6"), Category("TP-022"), Category("TP-037"), Category("TP-114"), Category("TC-PRS-015")]
    public async Task Should_ShowThePostedLiteralsAndTheState_When_AnIssueIsNamedByAPullRequest(string reached, string expectedState)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");

        await Flow.InStateAsync(hook, 1501, $"{key} a", reached, 1);

        var issue = await Flow.ReadAsync(key);
        var shown = issue.PullRequests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(shown.State.ToString(), Is.EqualTo(expectedState), "state");
            Assert.That(shown.Repository, Is.EqualTo("acme/solo"));
            Assert.That(shown.Number, Is.EqualTo(1501));
            Assert.That(shown.Title, Is.EqualTo($"{key} a"));
            Assert.That(shown.Url, Is.EqualTo("https://github.com/acme/solo/pull/1501"));
            Assert.That(shown.BaseBranch, Is.EqualTo("main"));
            Assert.That(shown.IntoDefaultBranch, Is.True, "intoDefaultBranch");
            Assert.That(shown.Delivers, Is.True, "delivers");
            Assert.That(shown.FromFork, Is.False, "fromFork");
            Assert.That(shown.AuthorLogin, Is.EqualTo("milo-gh"));
        });
    }

    [Test, Category("AC4"), Category("TP-024"), Category("TC-PRS-016")]
    public async Task Should_MoveTheCardOnlyAfterTheOutboxRuns_When_ASignedOpenedDeliveryArrives()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");

        var response = await Flow.SendAsync(hook, hook.Opened(1601, $"{key} y", 1));

        var beforeMarks = await Flow.MarksAsync(key);
        var beforeIssue = await Flow.ReadAsync(key);
        var pending = await Pulls.QueuedAsync(World.Company, Cancellation);
        await Flow.DrainAsync(hook);
        var afterMarks = await Flow.MarksAsync(key);
        var afterLinks = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), response.Content);
            Assert.That(beforeMarks.StatusName, Is.EqualTo("To do"), "status before the drain");
            Assert.That(beforeIssue.PullRequests, Is.Empty, "pullRequests before the drain");
            Assert.That(pending.Select(row => row.Status), Is.EqualTo(new[] { "PENDING" }), "outbox rows before the drain");
            Assert.That(afterMarks.StatusName, Is.EqualTo("In review"), "status after the drain");
            Assert.That(afterLinks, Has.Count.EqualTo(1), "links after the drain");
        });
    }

    [TestCase("title", "In review", true)]
    [TestCase("branch", "In review", true)]
    [TestCase("description", "In review", true)]
    [TestCase("mention", "To do", false)]
    [Category("AC4"), Category("AC7"), Category("TP-031"), Category("TP-032"), Category("TP-119"), Category("TC-PRS-017")]
    public async Task Should_DeliverOnlyAKeyInTheTitleTheBranchOrAfterAClosingWord_When_AnIssueIsNamed(string way, string status, bool delivers)
    {
        var world = await Parse.BuildAsync();

        await Flow.DeliverAsync(world.Hook, ReferencingWays.Naming(world.Hook, way, world.One, 1701, 1));

        var marks = await Flow.MarksAsync(world.One);
        var links = await Flow.LinksAsync(world.One);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo(status), "status");
            Assert.That(links.Select(link => link.Delivers), Is.EqualTo(new[] { delivers }), "delivers");
        });
    }

    [TestCase("close", "")]
    [TestCase("close", ":")]
    [TestCase("closes", "")]
    [TestCase("closes", ":")]
    [TestCase("closed", "")]
    [TestCase("closed", ":")]
    [TestCase("fix", "")]
    [TestCase("fix", ":")]
    [TestCase("fixes", "")]
    [TestCase("fixes", ":")]
    [TestCase("fixed", "")]
    [TestCase("fixed", ":")]
    [TestCase("resolve", "")]
    [TestCase("resolve", ":")]
    [TestCase("resolves", "")]
    [TestCase("resolves", ":")]
    [TestCase("resolved", "")]
    [TestCase("resolved", ":")]
    [TestCase("FIXES", "")]
    [TestCase("Fixes", ":")]
    [Category("AC4"), Category("TP-032"), Category("TC-PRS-018")]
    public async Task Should_DeliverTheIssue_When_AClosingWordPrecedesItsKey(string word, string colon)
    {
        var world = await Parse.BuildAsync();

        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(1801, "Work", 1) with { Description = $"{word}{colon} {world.One}" });

        var marks = await Flow.MarksAsync(world.One);
        var links = await Flow.LinksAsync(world.One);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo("In review"), "status");
            Assert.That(links.Select(link => link.Delivers), Is.EqualTo(new[] { true }), "delivers");
        });
    }

    [Test, Category("AC7"), Category("TP-032"), Category("TC-PRS-019"), Category("OQ7")]
    public async Task Should_DeliverOnlyTheKeyRightAfterTheWord_When_BodiesListSeveralKeysOrSeparateTheWord()
    {
        var world = await Parse.BuildAsync();

        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(1901, "Work", 1) with { Description = $"Fixes {world.One}, {world.Two}" });
        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(1902, "Work", 2) with { Description = $"This fixes the crash and {world.Three} too" });
        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(1903, "Work", 3) with { Description = $"closing {world.Three}" });

        var one = await Flow.MarksAsync(world.One);
        var two = await Flow.MarksAsync(world.Two);
        var three = await Flow.MarksAsync(world.Three);
        var twoLinks = await Flow.LinksAsync(world.Two);
        var threeLinks = await Flow.LinksAsync(world.Three);
        Assert.Multiple(() =>
        {
            Assert.That(one.StatusName, Is.EqualTo("In review"), "first key of the list");
            Assert.That(two.StatusName, Is.EqualTo("To do"), "second key of the list");
            Assert.That(three.StatusName, Is.EqualTo("To do"), "key after other words");
            Assert.That(twoLinks.Select(link => (link.Number, link.Delivers)), Is.EqualTo(new[] { (1901, false) }));
            Assert.That(threeLinks.Select(link => (link.Number, link.Delivers)), Is.EqualTo(new[] { (1902, false), (1903, false) }));
        });
    }

    [TestCase("PRS-10 a")]
    [TestCase("XPRS-1 a")]
    [TestCase("PRS-1x a")]
    [TestCase("aPRS-1")]
    [TestCase("PRS-1a")]
    [TestCase("PRS-12")]
    [Category("AC4"), Category("TP-033"), Category("TC-PRS-020")]
    public async Task Should_LeaveTheIssueUntouched_When_TheKeyIsInsideALongerWordOrNumber(string title)
    {
        var world = await Parse.BuildAsync();

        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(2001, title, 1));

        var marks = await Flow.MarksAsync(world.One);
        var links = await Flow.LinksAsync(world.One);
        Assert.Multiple(() =>
        {
            Assert.That(marks.StatusName, Is.EqualTo("To do"), "status");
            Assert.That(links, Is.Empty, "links");
        });
    }

    [TestCase("(PRS-1)")]
    [TestCase("[PRS-1]")]
    [TestCase("PRS-1.")]
    [TestCase("PRS-1")]
    [TestCase("_PRS-1")]
    [Category("AC4"), Category("TP-033"), Category("TC-PRS-020"), Category("Q-3")]
    public async Task Should_DeliverTheIssue_When_TheKeyIsASeparatedToken(string title)
    {
        var world = await Parse.BuildAsync();

        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(2002, title, 1));

        var marks = await Flow.MarksAsync(world.One);
        Assert.That(marks.StatusName, Is.EqualTo("In review"), title);
    }

    [Test, Category("AC4"), Category("TP-033"), Category("TC-PRS-020")]
    public async Task Should_DeliverTheIssue_When_TheHeadBranchBeginsWithTheKey()
    {
        var world = await Parse.BuildAsync();

        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(2003, "Work", 1) with { Head = "PRS-1-fix-login" });

        var marks = await Flow.MarksAsync(world.One);
        Assert.That(marks.StatusName, Is.EqualTo("In review"));
    }

    [Test, Category("AC7"), Category("TP-034"), Category("TP-038"), Category("TC-PRS-021")]
    public async Task Should_NameWithoutMoving_When_ARevertPullRequestIsOpenedAndMerged()
    {
        var world = await Parse.BuildAsync();
        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(2100, $"{world.One} first", 1));
        var revert = world.Hook.Opened(2101, $"Revert \"Fix {world.One}\"", 2) with { Head = "revert-prs-1", Description = $"Fixes {world.Two}" };

        await Flow.DeliverAsync(world.Hook, revert);
        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(2102, $"Reverts nothing {world.Three} revert", 3));
        await Flow.DeliverAsync(world.Hook, revert with { Action = "closed", Merged = true, UpdatedAt = Stamp.At(4) });

        var one = await Flow.MarksAsync(world.One);
        var two = await Flow.MarksAsync(world.Two);
        var three = await Flow.MarksAsync(world.Three);
        var oneLinks = await Flow.LinksAsync(world.One);
        var twoLinks = await Flow.LinksAsync(world.Two);
        Assert.Multiple(() =>
        {
            Assert.That(oneLinks.Single(link => link.Number == 2101).Delivers, Is.False, "the revert names the first issue");
            Assert.That(twoLinks.Single(link => link.Number == 2101).Delivers, Is.False, "the revert names the second issue");
            Assert.That(one.StatusName, Is.EqualTo("In review"), "first issue after the revert's merge");
            Assert.That(one.ReleaseId, Is.Null, "first issue's release");
            Assert.That(two.StatusName, Is.EqualTo("To do"), "second issue");
            Assert.That(three.StatusName, Is.EqualTo("In review"), "a title that merely contains the word delivers");
        });
    }

    [Test, Category("AC8"), Category("TP-035"), Category("TP-039"), Category("TP-040"), Category("TP-027"), Category("TP-067"), Category("TC-PRS-022")]
    public async Task Should_MoveEachIssueOfTheProjectOnly_When_OnePullRequestNamesSeveralKeys()
    {
        var world = await Parse.BuildAsync();
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var soloKey = await Flow.TaskInAsync(solo, "To do");
        var nextBefore = await BoardRows.NextIssueNumberAsync(World.Company, world.Project.Id, Cancellation);
        var countBefore = await TrackerRows.IssueCountAsync(World.Company, world.Project.Id, Cancellation);
        var title = $"{world.One} and {world.Two} and {world.One.ToLowerInvariant()} and {soloKey} and PRS-999 and {world.Epic}";

        var opened = await Flow.QueueAsync(world.Hook, world.Hook.Opened(2201, title, 1));
        await Flow.DrainAsync(world.Hook);
        var openedMarks = new[] { await Flow.MarksAsync(world.One), await Flow.MarksAsync(world.Two), await Flow.MarksAsync(world.Epic) };
        await Flow.DeliverAsync(world.Hook, world.Hook.Merged(2201, title, 2));

        var doneMarks = new[] { await Flow.MarksAsync(world.One), await Flow.MarksAsync(world.Two), await Flow.MarksAsync(world.Epic) };
        var soloMarks = await Flow.MarksAsync(soloKey);
        var soloLinks = await Flow.LinksAsync(soloKey);
        var oneLinks = await Flow.LinksAsync(world.One);
        var epicLinks = await Flow.LinksAsync(world.Epic);
        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        var nextAfter = await BoardRows.NextIssueNumberAsync(World.Company, world.Project.Id, Cancellation);
        var countAfter = await TrackerRows.IssueCountAsync(World.Company, world.Project.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), opened.Content);
            Assert.That(openedMarks.Select(marks => marks.StatusName), Is.EqualTo(new[] { "In review", "In review", "To do" }), "after opening");
            Assert.That(doneMarks.Select(marks => marks.StatusName), Is.EqualTo(new[] { "Done", "Done", "To do" }), "after the merge");
            Assert.That(oneLinks, Has.Count.EqualTo(1), "the duplicate key is one link");
            Assert.That(epicLinks, Has.Count.EqualTo(1), "the epic lists the pull request");
            Assert.That(soloMarks.StatusName, Is.EqualTo("To do"), "another project's issue");
            Assert.That(soloLinks, Is.Empty, "another project's issue lists nothing");
            Assert.That(queued.Select(row => row.Status), Is.All.EqualTo("SENT"), "no failed outbox row");
            Assert.That(nextAfter, Is.EqualTo(nextBefore), "the key counter");
            Assert.That(countAfter, Is.EqualTo(countBefore), "the issue count");
        });
    }

    [Test, Category("AC4"), Category("TP-031"), Category("TC-PRS-023")]
    public async Task Should_MakeOneLinkAndOneMove_When_TheKeyIsInTitleBranchAndDescription()
    {
        var world = await Parse.BuildAsync();
        var issueId = await TrackerRows.IssueIdAsync(World.Company, world.Three, Cancellation);
        var before = await BoardRows.ActionsAboutAsync(World.Company, issueId, Cancellation);

        await Flow.DeliverAsync(
            world.Hook,
            world.Hook.Opened(2301, $"{world.Three.ToLowerInvariant()} a", 1) with { Head = $"{world.Three}-a", Description = $"Fixes {world.Three}" });

        var marks = await Flow.MarksAsync(world.Three);
        var links = await Flow.LinksAsync(world.Three);
        var after = await BoardRows.ActionsAboutAsync(World.Company, issueId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(links, Has.Count.EqualTo(1), "links");
            Assert.That(marks.StatusName, Is.EqualTo("In review"), "status");
            Assert.That(after, Has.Count.EqualTo(before.Count + 1), "audit rows about the issue");
        });
    }

    [TestCase("New")]
    [TestCase("Refining")]
    [TestCase("To do")]
    [TestCase("Working")]
    [Category("AC4"), Category("TP-036"), Category("TC-PRS-035")]
    public async Task Should_PutTheCardInReviewWhateverItsOpeningStatus_When_ANamingPullRequestIsOpenedByEachWay(string status)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var byTitle = await Flow.TaskInAsync(solo, status);
        var byBranch = await Flow.TaskInAsync(solo, status);
        var byWord = await Flow.TaskInAsync(solo, status);

        await Flow.DeliverAsync(hook, ReferencingWays.Naming(hook, "title", byTitle, 3501, 1));
        await Flow.DeliverAsync(hook, ReferencingWays.Naming(hook, "branch", byBranch, 3502, 2));
        await Flow.DeliverAsync(hook, ReferencingWays.Naming(hook, "description", byWord, 3503, 3));

        var statuses = new[] { await Flow.MarksAsync(byTitle), await Flow.MarksAsync(byBranch), await Flow.MarksAsync(byWord) };
        var listed = new[] { (await Flow.LinksAsync(byTitle)).Count, (await Flow.LinksAsync(byBranch)).Count, (await Flow.LinksAsync(byWord)).Count };
        Assert.Multiple(() =>
        {
            Assert.That(statuses.Select(marks => marks.StatusName), Is.All.EqualTo("In review"));
            Assert.That(listed, Is.EqualTo(new[] { 1, 1, 1 }));
        });
    }

    [Test, Category("AC4"), Category("AC10"), Category("AC18"), Category("TP-049"), Category("TP-050"), Category("TP-051"), Category("TC-PRS-078")]
    public async Task Should_KeepTheCardAndRecordTheRefusal_When_TheWorkflowForbidsTheMoveOnOpeningOrClosing()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var opening = await Flow.TaskInAsync(solo, "To do");
        var closing = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(7802, $"{closing} earlier", 1));
        await Stage.RemoveMoveAsync(solo, IssueStatusRole.TO_DO, IssueStatusRole.IN_REVIEW);
        await Stage.RemoveMoveAsync(solo, IssueStatusRole.IN_REVIEW, IssueStatusRole.WORKING);

        var openedResponse = await Flow.QueueAsync(hook, hook.Opened(7801, $"{opening} x", 2));
        var closedResponse = await Flow.QueueAsync(hook, hook.Closed(7802, $"{closing} earlier", 3));
        await Flow.DrainAsync(hook);

        var openingMarks = await Flow.MarksAsync(opening);
        var closingMarks = await Flow.MarksAsync(closing);
        var openingLinks = await Flow.LinksAsync(opening);
        var closingLinks = await Flow.LinksAsync(closing);
        var refused = (await Pulls.AuditAsync(World.Company, solo.Id, Cancellation)).Count(entry => entry.Action == "issue.move_refused");
        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(openedResponse.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(closedResponse.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(openingMarks.StatusName, Is.EqualTo("To do"), "the opened card");
            Assert.That(closingMarks.StatusName, Is.EqualTo("In review"), "the closed card");
            Assert.That(openingLinks, Has.Count.EqualTo(1), "the opened card's link");
            Assert.That(closingLinks.Single().State, Is.EqualTo("CLOSED"), "the closed card's link");
            Assert.That(refused, Is.EqualTo(2), "issue.move_refused rows");
            Assert.That(queued.Select(row => row.Status), Is.All.EqualTo("SENT"), "no failed or stuck outbox row");
        });
    }

    [Test, Category("AC4"), Category("TP-086"), Category("TC-PRS-086")]
    public async Task Should_CreateTheLinkMergedAndCompleteTheIssue_When_TheFirstEventEverSeenIsAMerge()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");

        await Flow.DeliverAsync(hook, hook.Merged(8601, $"{key} x", 1));

        var marks = await Flow.MarksAsync(key);
        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(links.Select(link => link.State), Is.EqualTo(new[] { "MERGED" }), "link state");
            Assert.That(marks.StatusName, Is.EqualTo("Done"), "status");
            Assert.That(marks.ReleaseId, Is.EqualTo(solo.Main.OpenRelease), "release");
        });
    }

    [Test, Category("AC8"), Category("AC3"), Category("TP-087"), Category("TC-PRS-087")]
    public async Task Should_Accept202AndDoNothing_When_TheNamedIssueWasDeleted()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Seed.SoftDeleteIssueRowAsync(World.Company, key, Cancellation);

        var response = await Flow.QueueAsync(hook, hook.Opened(8701, $"{key} x", 1));
        await Flow.DrainAsync(hook);

        var links = await Flow.LinksAsync(key);
        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(links, Is.Empty, "links");
            Assert.That(queued.Select(row => row.Status), Is.All.EqualTo("SENT"), "no failed outbox row");
        });
    }

    [Test, Category("AC3"), Category("TP-087"), Category("TC-PRS-087"), Category("OQ20")]
    public async Task Should_RecordTheAnswer_When_AManagerConnectsARepositoryOfAnArchivedProject()
    {
        var old = await Stage.ProjectAsync("OLD", ProjectShape.Solo);
        var repository = await Seed.RepositoryRowAsync(World.Company, old.Id, "acme-old", null, Cancellation);
        await Seed.ProjectArchivedRowAsync(World.Company, old.Id, Cancellation);

        var response = await Flow.Connections(World.Manager.Token).ConnectRawAsync(old.Id, repository, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"OQ20 is open; the planned answer is 201: {response.Content}");
    }

    [Test, Category("AC4"), Category("AC6"), Category("TP-048"), Category("TP-106"), Category("TC-PRS-077"), Category("Q-10"), Category("OQ12")]
    public async Task Should_LeaveWhatAPersonsMoveLeaves_When_ABlockedCardIsOpenedOrMerged()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var byPullRequest = await Flow.TaskInAsync(solo, "To do");
        var byPerson = await Flow.TaskInAsync(solo, "To do");
        var mergedBlocked = await Flow.TaskInAsync(solo, "In review");
        var droppedBlocked = await Flow.TaskInAsync(solo, "In review");
        await Stage.MarkBlockedAsync(byPullRequest);
        await Stage.MarkBlockedAsync(byPerson);
        await Stage.MarkBlockedAsync(mergedBlocked);
        await Stage.MarkBlockedAsync(droppedBlocked);

        await Flow.DeliverAsync(hook, hook.Opened(7701, $"{byPullRequest} x", 1));
        await Flow.MemberDropsAsync(solo, byPerson, IssueStatusRole.IN_REVIEW);
        await Flow.DeliverAsync(hook, hook.Merged(7702, $"{mergedBlocked} x", 2));
        await Flow.MemberDropsAsync(solo, droppedBlocked, IssueStatusRole.DONE);

        var opened = await Flow.MarksAsync(byPullRequest);
        var moved = await Flow.MarksAsync(byPerson);
        var merged = await Flow.MarksAsync(mergedBlocked);
        var dropped = await Flow.MarksAsync(droppedBlocked);
        Assert.Multiple(() =>
        {
            Assert.That((opened.StatusName, opened.BlockedAt is not null), Is.EqualTo((moved.StatusName, moved.BlockedAt is not null)), "opened against moved");
            Assert.That((merged.StatusName, merged.BlockedAt is not null), Is.EqualTo((dropped.StatusName, dropped.BlockedAt is not null)), "merged against dropped");
        });
    }
}
