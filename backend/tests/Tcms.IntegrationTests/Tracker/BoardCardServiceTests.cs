using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tracker.Boards;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The board's contents and the backlog: the lanes, the filter — an OR within a category, an AND across them — and what a card face
/// carries. Ports the Java <c>tracker.board.BoardCardServiceTest</c> (plan 030 Q2).
/// </summary>
[TestFixture]
public sealed class BoardCardServiceTests : InProcessTest
{
    private Guid company;
    private Guid developer;
    private Guid manager;
    private BoardFlow boards = null!;
    private IssueRows issues = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "CARD", "Board Card Project", Cancellation);
        manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [project], Cancellation);
        developer = await Seed.TrackerMemberAsync(company, "Dana Dev", RoleIds.Manager, [project], Cancellation);
        boards = new BoardFlow(new TrackerServices(App, company), manager, project, Cancellation);
        issues = new IssueRows(Seed, company, project, "CARD", Cancellation);
    }

    private static IReadOnlyList<string> KeysOf(BoardContents contents) =>
        contents.Lanes.SelectMany(lane => lane.Cards).Select(card => card.Key).ToList();

    [Test]
    public async Task Should_PutEveryCardInOneLaneInRankOrder_When_NoStoryHasAnEpic()
    {
        var first = await issues.StoryAsync("first");
        var second = await issues.StoryAsync("second");

        var contents = await boards.ContentsAsync(await boards.IntakeBoardIdAsync());

        Assert.Multiple(() =>
        {
            Assert.That(contents.Lanes, Has.Count.EqualTo(1));
            Assert.That(contents.Lanes.Select(lane => lane.Key), Has.All.Null);
            Assert.That(KeysOf(contents), Is.EqualTo(new[] { first, second }));
        });
    }

    [Test]
    public async Task Should_PutTheNoEpicLaneLast_When_TheBoardIsSwimlanedByEpic()
    {
        var epic = await issues.EpicAsync("Payments");
        await issues.StoryAsync("under the epic", epic);
        await issues.StoryAsync("no epic at all");

        var contents = await boards.ContentsAsync(await boards.PerStatusBoardAsync("Lanes", SwimlaneBy.EPIC));

        Assert.Multiple(() =>
        {
            Assert.That(contents.Lanes, Has.Count.GreaterThanOrEqualTo(2));
            Assert.That(contents.Lanes.Last().Key, Is.Null);
            Assert.That(contents.Lanes.Last().Label, Is.EqualTo("No epic"));
        });
    }

    [Test]
    public async Task Should_CountCompletionOverTheLanesCards_When_AnEpicLaneIsRead()
    {
        var epic = await issues.EpicAsync("Payments");
        var shipped = await issues.StoryAsync("shipped", epic);
        await issues.StoryAsync("still going", epic);
        await issues.DoneAsync(shipped);

        var contents = await boards.ContentsAsync(await boards.PerStatusBoardAsync("Lanes", SwimlaneBy.EPIC));

        var completion = contents.Lanes.Single(lane => lane.Label == "Payments").Completion;
        Assert.Multiple(() =>
        {
            Assert.That(completion.Total, Is.EqualTo(2));
            Assert.That(completion.Done, Is.EqualTo(1));
            Assert.That(completion.Percent, Is.EqualTo(50));
            Assert.That(completion.Basis, Is.EqualTo(IssueCompletionBasis.COUNT), "the basis travels beside the number");
        });
    }

    [Test]
    public async Task Should_OrWithinACategoryAndAndAcrossThem_When_TwoLabelsAndOneAssigneeFilter()
    {
        var red = await boards.LabelAsync("red");
        var blue = await boards.LabelAsync("blue");
        var green = await boards.LabelAsync("green");
        var redAndMine = await issues.AssignedStoryAsync("red, mine", developer, "MEDIUM");
        var blueAndMine = await issues.AssignedStoryAsync("blue, mine", developer, "MEDIUM");
        var greenAndMine = await issues.AssignedStoryAsync("green, mine", developer, "MEDIUM");
        var redAndTheirs = await issues.AssignedStoryAsync("red, theirs", manager, "MEDIUM");
        await boards.PutLabelsAsync(redAndMine, red);
        await boards.PutLabelsAsync(blueAndMine, blue);
        await boards.PutLabelsAsync(greenAndMine, green);
        await boards.PutLabelsAsync(redAndTheirs, red);

        var contents = await boards.ContentsAsync(
            await boards.IntakeBoardIdAsync(), BoardCardFilter.None with { LabelIds = [red, blue], AssigneeIds = [developer] });

        Assert.That(KeysOf(contents), Is.EquivalentTo(new[] { redAndMine, blueAndMine }));
    }

    [Test]
    public async Task Should_CarryLabelsSubtaskCountsAndLegalMoves_When_ACardIsRead()
    {
        var red = await boards.LabelAsync("red");
        var parent = await issues.AssignedStoryAsync("a story with sub-tasks", developer, "HIGH");
        var doneChild = await issues.TaskAsync("done bit", parent);
        await issues.TaskAsync("open bit", parent);
        await issues.DoneAsync(doneChild);
        await boards.PutLabelsAsync(parent, red);

        var card = await boards.CardAsync(await boards.IntakeBoardIdAsync(), parent);

        Assert.Multiple(() =>
        {
            Assert.That(card.Labels.Select(label => label.Name), Is.EqualTo(new[] { "red" }));
            Assert.That(card.SubtaskTotal, Is.EqualTo(2));
            Assert.That(card.SubtaskDone, Is.EqualTo(1));
            Assert.That(card.Priority, Is.EqualTo(Priority.HIGH));
            Assert.That(card.Assignee?.DisplayName, Is.EqualTo("Dana Dev"));
            Assert.That(
                card.AllowedTransitions.Select(status => status.Name), Does.Contain("Refining"),
                "the legal set travels with the card, before the drag starts");
        });
    }

    [Test]
    public async Task Should_ShowItsStoredStatusAndOfferMoves_When_TheCardIsAnEpics()
    {
        var epic = await issues.EpicAsync("Payments");
        await issues.DoneAsync(await issues.StoryAsync("the only story", epic));
        await issues.MoveAsync(epic, "To do");

        var card = await boards.CardAsync(await boards.IntakeBoardIdAsync(), epic);

        Assert.Multiple(() =>
        {
            Assert.That(card.TypeLevel, Is.EqualTo(IssueLevel.EPIC));
            Assert.That(card.Status.Name, Is.EqualTo("To do"), "where it was left, not where its stories are");
            Assert.That(card.AllowedTransitions, Is.Not.Empty);
        });
    }

    [Test]
    public async Task Should_NudgeAndNotMoveTheEpic_When_AllItsStoriesAreDone()
    {
        var epic = await issues.EpicAsync("Payments");
        await issues.DoneAsync(await issues.StoryAsync("the only story", epic));
        await issues.MoveAsync(epic, "To do");

        var card = await boards.CardAsync(await boards.IntakeBoardIdAsync(), epic);

        Assert.Multiple(() =>
        {
            Assert.That(card.AllStoriesDone, Is.True);
            Assert.That(card.Status.Name, Is.EqualTo("To do"));
        });
    }

    [Test]
    public async Task Should_NotNudgeTheEpic_When_ItIsAlreadyDone()
    {
        var epic = await issues.EpicAsync("Payments");
        await issues.DoneAsync(await issues.StoryAsync("the only story", epic));
        await issues.DoneAsync(epic);
        var board = await boards.BoardIdAsync("Board");

        // 037 B4: Board lists no epic, so its listing cannot show this card. A drop onto the column that already claims the
        // epic's status writes nothing and answers the card as the board would draw it.
        var card = (await boards.MovedAsync(board, epic, await boards.ColumnIdAsync(board, "In release"))).Card;

        Assert.That(card.AllStoriesDone, Is.False);
    }

    [Test]
    public async Task Should_NotNudgeTheEpic_When_ItHasNoStories()
    {
        var epic = await issues.EpicAsync("Payments");

        var card = await boards.CardAsync(await boards.IntakeBoardIdAsync(), epic);

        Assert.That(card.AllStoriesDone, Is.False);
    }

    [Test]
    public async Task Should_NumberUnfinishedWorkFromOneWithoutEpics_When_TheBacklogIsRead()
    {
        var epic = await issues.EpicAsync("Payments");
        var first = await issues.StoryAsync("first", epic);
        var second = await issues.StoryAsync("second", epic);
        await issues.DoneAsync(await issues.StoryAsync("finished", epic));

        var rows = await boards.BacklogAsync();

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Key), Is.EqualTo(new[] { first, second }));
            Assert.That(rows.Select(row => row.Position), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(rows.Select(row => row.EpicKey), Has.All.EqualTo(epic));
        });
    }

    [Test]
    public async Task Should_CountTheWipBreachOverTheProject_When_AFilterHidesACard()
    {
        var board = await boards.PerStatusBoardAsync("Limited", limitedColumn: "New", limit: 1);
        var red = await boards.LabelAsync("red");
        var tagged = await issues.StoryAsync("tagged");
        await issues.StoryAsync("untagged");
        await boards.PutLabelsAsync(tagged, red);

        var filtered = await boards.ContentsAsync(board, BoardCardFilter.None with { LabelIds = [red] });

        Assert.Multiple(() =>
        {
            Assert.That(KeysOf(filtered), Is.EqualTo(new[] { tagged }));
            Assert.That(filtered.Breaches.Select(breach => (breach.Count, breach.Limit)), Is.EqualTo(new[] { (2, 1) }));
        });
    }

    [Test]
    public async Task Should_CarryTheImmediateParentsKey_When_CardsNest()
    {
        var epic = await issues.EpicAsync("Payments");
        var story = await issues.StoryAsync("Guest checkout", epic);
        var task = await issues.TaskAsync("the form", story);
        await issues.MoveAsync(story, "To do");
        await issues.MoveAsync(task, "To do");
        var building = await boards.BoardIdAsync("Board");

        // 037 B4: Board lists no epic and Refinement no task, so each card is read from the board that lists it.
        var parents = new[]
        {
            (await boards.CardAsync(building, task)).ParentKey,
            (await boards.CardAsync(building, story)).ParentKey,
            (await boards.CardAsync(await boards.IntakeBoardIdAsync(), epic)).ParentKey,
        };

        Assert.That(parents, Is.EqualTo(new[] { story, epic, null }));
    }

    [Test]
    public async Task Should_CountOnlyTasksThisBoardDoesNotShow_When_AStoryRowListsElsewhere()
    {
        var story = await issues.StoryAsync("Guest checkout");
        var shownOnBoth = await issues.TaskAsync("shown on both boards", story);
        var onlyOnRefinement = await issues.TaskAsync("only on Refinement", story);
        await issues.MoveAsync(story, "Working");
        await issues.MoveAsync(shownOnBoth, "To do");
        await issues.MoveAsync(onlyOnRefinement, "Refining");

        var onDev = await boards.CardAsync(await boards.BoardIdAsync("Board"), story);

        Assert.Multiple(() =>
        {
            Assert.That(onDev.SubtaskTotal, Is.EqualTo(2));
            Assert.That(
                onDev.Elsewhere.Select(elsewhere => (elsewhere.BoardName, elsewhere.Count)),
                Is.EqualTo(new[] { ("Refinement", 1) }));
        });
    }

    [Test]
    public async Task Should_CarryAnEmptyElsewhere_When_EveryTaskIsShownHere()
    {
        var story = await issues.StoryAsync("Guest checkout");
        await issues.TaskAsync("still to be picked up", story);

        var card = await boards.CardAsync(await boards.IntakeBoardIdAsync(), story);

        Assert.That(card.Elsewhere, Is.Empty);
    }

    [Test]
    public async Task Should_BorrowTheStorysCasesAndUnionTheSubtree_When_CardsSummariseLinkedCases()
    {
        var epic = await issues.EpicAsync("Payments");
        var first = await issues.StoryAsync("Guest checkout", epic);
        var second = await issues.StoryAsync("Saved cards", epic);
        var subtask = await issues.SubTaskAsync("the form", first);
        var storyLevelTask = await issues.TaskAsync("a Task, which is STORY level", first);
        var onlyFirst = await issues.CaseLastSeenAsync("the guest reaches the card form", "PASSED");
        var shared = await issues.CaseLastSeenAsync("the total is right", "FAILED");
        var onlySecond = await issues.CaseLastSeenAsync("a saved card is offered", "BLOCKED");
        var neverRun = await issues.CaseAsync("nobody has run this one");
        await issues.LinkAsync(first, onlyFirst.Id);
        await issues.LinkAsync(first, shared.Id);
        await issues.LinkAsync(second, shared.Id);
        await issues.LinkAsync(second, onlySecond.Id);
        await issues.LinkAsync(second, neverRun.Id);
        foreach (var key in new[] { first, second, subtask, storyLevelTask })
        {
            await issues.MoveAsync(key, "To do");
        }

        // 037 B4: Board lists no epic and Refinement no sub-task, so each card is read from the board that lists it.
        var board = await boards.BoardIdAsync("Board");

        var firstSummary = (await boards.CardAsync(board, first)).LinkedCases;
        var secondSummary = (await boards.CardAsync(board, second)).LinkedCases;
        var subtaskSummary = (await boards.CardAsync(board, subtask)).LinkedCases;
        var taskSummary = (await boards.CardAsync(board, storyLevelTask)).LinkedCases;
        var epicSummary = (await boards.CardAsync(await boards.IntakeBoardIdAsync(), epic)).LinkedCases;

        Assert.Multiple(() =>
        {
            Assert.That(firstSummary, Is.EqualTo(new LinkedCasesSummary(total: 2, passing: 1, failing: 1, blocked: 0, notRun: 0)));
            Assert.That(secondSummary, Is.EqualTo(new LinkedCasesSummary(total: 3, passing: 0, failing: 1, blocked: 1, notRun: 1)));
            Assert.That(subtaskSummary, Is.EqualTo(firstSummary), "a sub-task shows its parent story's");
            Assert.That(taskSummary, Is.Null, "a STORY-level Task borrows nothing");
            Assert.That(
                epicSummary, Is.EqualTo(new LinkedCasesSummary(total: 4, passing: 1, failing: 1, blocked: 1, notRun: 1)),
                "the shared case is one case however many stories claim it");
        });
    }

    [Test]
    public async Task Should_CountAsNotRun_When_TheLastResultIsNoVerdict()
    {
        var story = await issues.StoryAsync("Guest checkout");
        var withHealth = await issues.LinkCasesLastSeenAsync(
            story, "PASSED", "FAILED", "BLOCKED", "SKIPPED", "RETEST", "UNTESTED", "WIP");
        await issues.LinkAsync(story, (await issues.CaseAsync("no health row at all")).Id);

        var summary = (await boards.CardAsync(await boards.IntakeBoardIdAsync(), story)).LinkedCases;

        Assert.Multiple(() =>
        {
            Assert.That(withHealth, Is.EqualTo(7));
            Assert.That(summary, Is.EqualTo(new LinkedCasesSummary(total: 8, passing: 1, failing: 1, blocked: 1, notRun: 5)));
        });
    }

    [Test]
    public async Task Should_CarryNoSummary_When_NothingIsLinked()
    {
        var story = await issues.StoryAsync("nothing linked");

        var card = await boards.CardAsync(await boards.IntakeBoardIdAsync(), story);

        Assert.That(card.LinkedCases, Is.Null, "null, never a zeroed summary");
    }

    [Test]
    public async Task Should_NotCountTheLink_When_ItsCaseNoLongerExists()
    {
        var story = await issues.StoryAsync("Guest checkout");
        var live = await issues.CaseLastSeenAsync("a case that exists", "PASSED");
        await issues.LinkAsync(story, live.Id);
        await issues.LinkAsync(story, Ids.NewId());

        var card = await boards.CardAsync(await boards.IntakeBoardIdAsync(), story);

        Assert.That(card.LinkedCases, Is.EqualTo(new LinkedCasesSummary(total: 1, passing: 1, failing: 0, blocked: 0, notRun: 0)));
    }

    [Test]
    public async Task Should_SayWhetherCriteriaExist_When_ACardIsRead()
    {
        var without = await issues.StoryAsync("nothing agreed yet");
        var with = await issues.StoryAsync("agreed");
        await Seed.AcceptanceCriterionRowAsync(company, with, Cancellation);
        var board = await boards.IntakeBoardIdAsync();

        var flags = new[]
        {
            (await boards.CardAsync(board, without)).HasAcceptanceCriteria,
            (await boards.CardAsync(board, with)).HasAcceptanceCriteria,
        };

        Assert.That(flags, Is.EqualTo(new[] { false, true }));
    }
}
