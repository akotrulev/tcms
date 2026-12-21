using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC4, AC7 (<c>openReleases</c>), AC9 (the Done window), AC12 (the board's <c>blocked</c> filter), AC14 (the card's fields) of
/// <c>docs/specs/2026-12-20-three-column-board-design.md</c> (TP-032–TP-047, TP-092). Every arm reads <c>openReleases</c>, a window
/// or a card field, so B4's gate runs this class, not B3's. A Done card is staged by SQL at <c>TargetNow</c> minus N days and an hour;
/// the listing assumes it reads the host's clock, as the rest of the tracker does.
/// </summary>
[TestFixture]
public sealed class BoardListingTests : BoardTest
{
    [Test, Category("AC4"), Category("TP-032"), Category("TC-BRD-014")]
    public async Task Should_ServeEachBoardsKindInPositionOrder_When_TheBoardsAreListed()
    {
        var boards = await ManagerBoards.ListAsync(World.Yard.Id, Cancellation);

        var buildingId = boards.Single(board => board.Kind == BoardKind.BUILDING).Id;
        var building = await ManagerBoards.GetAsync(buildingId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(boards.Select(board => board.Kind), Is.EqualTo(new[] { BoardKind.BUILDING, BoardKind.REFINEMENT }));
            Assert.That(building.Kind, Is.EqualTo(BoardKind.BUILDING));
        });
    }

    [Test, Category("AC4"), Category("TP-032")]
    public async Task Should_Answer404_When_TheBoardIsUnknown()
    {
        var response = await ManagerBoards.GetRawAsync(Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test, Category("AC4"), Category("TP-033"), Category("TC-BRD-014")]
    public async Task Should_ListAStoryATaskABugASpikeAndASubTaskAndNoEpic_When_TheBuildingBoardIsRead()
    {
        var keys = new List<string>
        {
            await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "A story", typeName: "Story"),
            await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "A task", typeName: "Task"),
            await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "A bug", typeName: "Bug"),
            await Stage.CardAsync(World.Yard, IssueStatusRole.IN_REVIEW, "A spike", typeName: "Spike"),
            await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "A sub-task", typeName: "Sub-task"),
        };
        var epic = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "An epic", typeName: "Epic");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var listed = CardsOf(await MemberBoards.CardsAsync(moves.Board.Id, Cancellation)).Select(card => card.Key).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.SupersetOf(keys), "the five non-epics");
            Assert.That(listed, Does.Not.Contain(epic), "the epic");
        });
    }

    [Test, Category("AC4"), Category("TP-034"), Category("TC-BRD-015"), Category("TC-BRD-016")]
    public async Task Should_ListAnEpicAndAStoryAndNoTask_When_TheRefinementBoardIsRead()
    {
        var epic = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "An epic", typeName: "Epic");
        var story = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "A story", typeName: "Story");
        var task = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "A task", typeName: "Task");
        var refinement = await Stage.RefinementAsync(World.Yard);

        var listed = CardsOf(await MemberBoards.CardsAsync(refinement.Id, Cancellation)).Select(card => card.Key).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(listed, Does.Contain(epic), "the epic in To do");
            Assert.That(listed, Does.Contain(story), "the story in To do");
            Assert.That(listed, Does.Not.Contain(task), "the task");
        });
    }

    [Test, Category("AC4"), Category("TP-034"), Category("TC-BRD-015")]
    public async Task Should_ListAStoryInToDoOnBothBoardsAndAStoryInNewOnlyOnRefinement()
    {
        var ready = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Ready story", typeName: "Story");
        var fresh = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Fresh story", typeName: "Story");
        await Stage.PutInStatusAsync(fresh, await BoardRows.FirstStatusIdAsync(World.Company, World.Yard.Id, Cancellation));
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);
        var refinement = await Stage.RefinementAsync(World.Yard);

        var onBuilding = CardsOf(await MemberBoards.CardsAsync(moves.Board.Id, Cancellation)).Select(card => card.Key).ToList();
        var onRefinement = CardsOf(await MemberBoards.CardsAsync(refinement.Id, Cancellation)).Select(card => card.Key).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(onBuilding, Does.Contain(ready), "the story in To do on Board");
            Assert.That(onRefinement, Does.Contain(ready), "the story in To do on Refinement");
            Assert.That(onRefinement, Does.Contain(fresh), "the story in New on Refinement");
            Assert.That(onBuilding, Does.Not.Contain(fresh), "the story in New on Board");
        });
    }

    [Test, Category("AC4"), Category("TP-034"), Category("TC-BRD-015")]
    public async Task Should_ListAnEpicInToDoOnlyOnRefinement()
    {
        var epic = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "An epic", typeName: "Epic");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);
        var refinement = await Stage.RefinementAsync(World.Yard);

        var onBuilding = CardsOf(await MemberBoards.CardsAsync(moves.Board.Id, Cancellation)).Select(card => card.Key).ToList();
        var onRefinement = CardsOf(await MemberBoards.CardsAsync(refinement.Id, Cancellation)).Select(card => card.Key).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(onRefinement, Does.Contain(epic), "on Refinement");
            Assert.That(onBuilding, Does.Not.Contain(epic), "on Board");
        });
    }

    [Test, Category("AC4"), Category("TP-035"), Category("TC-BRD-016")]
    public async Task Should_ListTasksOnRefinement_When_TheTaskTypeIsFlaggedByTheRow()
    {
        var task = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "A task", typeName: "Task");
        await Seed.IssueTypeNeedsRefinementRowAsync(World.Company, World.Yard.Id, "Task", true, Cancellation);
        var refinement = await Stage.RefinementAsync(World.Yard);

        var listed = CardsOf(await MemberBoards.CardsAsync(refinement.Id, Cancellation)).Select(card => card.Key).ToList();

        Assert.That(listed, Does.Contain(task), "the task on Refinement");
    }

    [Test, Category("AC7"), Category("TP-036"), Category("TC-BRD-040")]
    public async Task Should_ServeEachActiveStacksOpenReleaseInStackOrder_When_TheBuildingBoardIsRead()
    {
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var contents = await MemberBoards.CardsAsync(moves.Board.Id, Cancellation);

        Assert.That(
            contents.OpenReleases.Select(release => (release.StackName, release.Version)),
            Is.EqualTo(new[] { ("Backend", "1.1.0"), ("Frontend", "2.0.0") }));
    }

    [Test, Category("AC7"), Category("TP-036"), Category("TC-BRD-040")]
    public async Task Should_LeaveOutAnArchivedStacksRelease_When_TheBuildingBoardIsRead()
    {
        await Api.Stacks(World.Manager.Token).ArchiveAsync(World.Yard.Frontend.Id, HttpStatusCode.OK, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var contents = await MemberBoards.CardsAsync(moves.Board.Id, Cancellation);

        Assert.That(
            contents.OpenReleases.Select(release => (release.StackName, release.Version)), Is.EqualTo(new[] { ("Backend", "1.1.0") }));
    }

    [Test, Category("AC7"), Category("TP-037"), Category("TC-BRD-040")]
    public async Task Should_ServeNoOpenReleases_When_TheRefinementBoardIsRead()
    {
        var refinement = await Stage.RefinementAsync(World.Yard);

        var contents = await MemberBoards.CardsAsync(refinement.Id, Cancellation);

        Assert.That(contents.OpenReleases, Is.Empty);
    }

    [Test, Category("AC7"), Category("AC15"), Category("TP-037"), Category("TC-BRD-040")]
    public async Task Should_ServeNoOpenReleases_When_NoColumnClaimsTheDoneRoleStatus()
    {
        var moves = await Stage.MovesAsync(World.Yard, World.Manager.Token);
        var board = await ManagerBoards.GetAsync(moves.Board.Id, Cancellation);
        await ManagerBoards.UpdateAsync(board.Id, board.AsInput().WithoutColumn(moves.Board.Column(IssueStatusRole.DONE)), Cancellation);

        var contents = await MemberBoards.CardsAsync(board.Id, Cancellation);

        Assert.That(contents.OpenReleases, Is.Empty);
    }

    [TestCase(13)]
    [TestCase(14)]
    [Category("AC9"), Category("TP-038"), Category("TC-BRD-043")]
    public async Task Should_ListADoneIssueInNoRelease_When_ItEnteredDoneWithinFourteenDays(int days)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Done without a release");
        await Stage.AgeAsync(key, days);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var card = await moves.CardAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(card.ColumnId, Is.EqualTo(moves.Board.Column(IssueStatusRole.DONE)), $"column at {days} days");
            Assert.That(card.ReleaseState, Is.Null, $"release state at {days} days");
        });
    }

    [Test, Category("AC9"), Category("TP-038"), Category("TC-BRD-043")]
    public async Task Should_NotListADoneIssueInNoRelease_When_ItEnteredDoneFifteenDaysAgo()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Done long ago");
        await Stage.AgeAsync(key, 15);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var listed = CardsOf(await MemberBoards.CardsAsync(moves.Board.Id, Cancellation)).Select(card => card.Key).ToList();

        Assert.That(listed, Does.Not.Contain(key));
    }

    [Test, Category("AC9"), Category("TP-039"), Category("TC-BRD-044")]
    public async Task Should_ReadTheWindowFromTheLastEntryIntoDone_When_TheIssueWasFirstDoneFortyDaysAgo()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Done twice");
        await Seed.IssueDoneAtRowAsync(World.Company, key, Stage.AgedBy(40), Cancellation);
        await Stage.AgeAsync(key, 2);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var listed = CardsOf(await MemberBoards.CardsAsync(moves.Board.Id, Cancellation)).Select(card => card.Key).ToList();

        Assert.That(listed, Does.Contain(key));
    }

    [Test, Category("AC9"), Category("TP-040"), Category("TC-BRD-044")]
    public async Task Should_ListADoneIssueOfAnOpenRelease_When_ItEnteredDoneThirtyDaysAgo()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Old but in the release", World.Yard.Backend, Placement.Included);
        await Stage.AgeAsync(key, 30);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var card = await moves.CardAsync(key);

        Assert.That(card.ReleaseVersion, Is.EqualTo("1.1.0"));
    }

    [Test, Category("AC9"), Category("AC7"), Category("TP-041"), Category("TC-BRD-041")]
    public async Task Should_CarryNoReleaseStateAndNoVersion_When_ADoneIssueIsInNoRelease()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Done without a release");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var card = await moves.CardAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(card.ReleaseState, Is.Null, "releaseState");
            Assert.That(card.ReleaseVersion, Is.Null, "releaseVersion");
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    [Category("AC9"), Category("TP-042"), Category("TC-BRD-045")]
    public async Task Should_NotListADoneIssueOfACutOrClosedRelease(bool closed)
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.DONE, "Shipped", closed);
        var moves = await Stage.MovesAsync(cold, World.Member.Token);

        var listed = CardsOf(await MemberBoards.CardsAsync(moves.Board.Id, Cancellation)).Select(card => card.Key).ToList();

        Assert.That(listed, Does.Not.Contain(key), $"closed release: {closed}");
    }

    [Test, Category("AC9"), Category("TP-042"), Category("TC-BRD-045")]
    public async Task Should_ListAnIssueOfACutReleaseInWorking_When_ItWasMovedBackOutOfDone()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.WORKING, "Shipped, then reopened", closed: false);
        var moves = await Stage.MovesAsync(cold, World.Member.Token);

        var card = await moves.CardAsync(key);

        Assert.That(card.ColumnId, Is.EqualTo(moves.Board.Column(IssueStatusRole.WORKING)));
    }

    [Test, Category("AC12"), Category("TP-043"), Category("TC-BRD-060")]
    public async Task Should_ListOnlyBlockedCards_When_TheFilterIsTrue()
    {
        var (blocked, _) = await Stage.TwoCardsOneBlockedAsync(World.Yard);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var contents = await MemberBoards.CardsAsync(moves.Board.Id, new BoardQuery { Blocked = true }, Cancellation);

        Assert.That(CardsOf(contents).Select(card => card.Key), Is.EqualTo(new[] { blocked }));
    }

    [Test, Category("AC12"), Category("TP-043"), Category("TC-BRD-060")]
    public async Task Should_ListOnlyTheOthers_When_TheFilterIsFalse()
    {
        var (_, open) = await Stage.TwoCardsOneBlockedAsync(World.Yard);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var contents = await MemberBoards.CardsAsync(moves.Board.Id, new BoardQuery { Blocked = false }, Cancellation);

        Assert.That(CardsOf(contents).Select(card => card.Key), Is.EqualTo(new[] { open }));
    }

    [Test, Category("AC12"), Category("TP-043"), Category("TC-BRD-060")]
    public async Task Should_ListAllOfThem_When_TheFilterIsAbsent()
    {
        var (blocked, open) = await Stage.TwoCardsOneBlockedAsync(World.Yard);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var contents = await MemberBoards.CardsAsync(moves.Board.Id, Cancellation);

        Assert.That(CardsOf(contents).Select(card => card.Key), Is.EquivalentTo(new[] { blocked, open }));
    }

    [Test, Category("AC14"), Category("TP-044"), Category("TC-BRD-017")]
    public async Task Should_CarryTheCardFields_When_AStagedStoryIsListed()
    {
        var epic = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Checkout", typeName: "Epic");
        var story = await Stage.CreateAsync(
            World.Yard, "Story", "Pay by card", ("parentKey", epic), ("priority", "HIGH"), ("assigneeId", World.Member.Id),
            ("dueDate", "2026-12-01"), ("agentEligible", true));
        await Stage.PutInStatusAsync(story, await Stage.StatusAsync(World.Yard, IssueStatusRole.WORKING));
        await Seed.PlaceIssueRowAsync(World.Company, story, World.Yard.Backend.Id, World.Yard.Backend.OpenRelease, null, Cancellation);
        await Seed.IssueLabelRowAsync(World.Company, World.Yard.Id, story, "payments", Cancellation);
        var first = await Stage.CreateAsync(World.Yard, "Sub-task", "Form", ("parentKey", story));
        await Stage.CreateAsync(World.Yard, "Sub-task", "API", ("parentKey", story));
        await Stage.CreateAsync(World.Yard, "Sub-task", "Tests", ("parentKey", story));
        await Stage.PutInStatusAsync(first, await Stage.StatusAsync(World.Yard, IssueStatusRole.DONE));
        await Stage.MarkBlockedAsync(story);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var card = await moves.CardAsync(story);

        Assert.Multiple(() =>
        {
            Assert.That(card.TypeName, Is.EqualTo("Story"), "type");
            Assert.That(card.Title, Is.EqualTo("Pay by card"), "title");
            Assert.That(card.Priority, Is.EqualTo(Priority.HIGH), "priority");
            Assert.That(card.Assignee?.Id, Is.EqualTo(World.Member.Id), "assignee");
            Assert.That(card.Stack?.Name, Is.EqualTo("Backend"), "stack");
            Assert.That(card.Stack?.Id, Is.EqualTo(World.Yard.Backend.Id), "stack id");
            Assert.That(card.Labels.Select(label => label.Name), Is.EqualTo(new[] { "payments" }), "labels");
            Assert.That(card.SubtaskTotal, Is.EqualTo(3), "subtaskTotal");
            Assert.That(card.SubtaskDone, Is.EqualTo(1), "subtaskDone");
            // the contract's dueDate is a date: compare the calendar day, not an instant in the test client's zone (plan 037 D25)
            Assert.That(card.DueDate?.DateTime, Is.EqualTo(new DateTime(2026, 12, 1)), "dueDate");
            Assert.That(card.Overdue, Is.True, "overdue");
            Assert.That(card.AgentEligible, Is.True, "agentEligible");
            Assert.That(card.Blocked?.Reason, Is.EqualTo("Waiting on the Backend release key"), "blocked");
        });
    }

    [Test, Category("AC14"), Category("AC6"), Category("TP-045"), Category("TC-BRD-018")]
    public async Task Should_ReadTargetingAndTheVersion_When_TheIssueTargetsAnOpenRelease()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Targeting", World.Yard.Backend, Placement.Targeting);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var card = await moves.CardAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(card.ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING), "releaseState");
            Assert.That(card.ReleaseVersion, Is.EqualTo("1.1.0"), "releaseVersion");
        });
    }

    [Test, Category("AC14"), Category("AC6"), Category("TP-045"), Category("TC-BRD-018")]
    public async Task Should_ReadInAndTheVersion_When_TheIssueIsIncluded()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Included", World.Yard.Frontend, Placement.Included);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var card = await moves.CardAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(card.ReleaseState, Is.EqualTo(IssueReleaseState.IN), "releaseState");
            Assert.That(card.ReleaseVersion, Is.EqualTo("2.0.0"), "releaseVersion");
        });
    }

    [Test, Category("AC14"), Category("AC6"), Category("TP-045"), Category("TC-BRD-018")]
    public async Task Should_ReadNullAndNull_When_TheIssueHasNoRelease()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Unplaced");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var card = await moves.CardAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(card.ReleaseState, Is.Null, "releaseState");
            Assert.That(card.ReleaseVersion, Is.Null, "releaseVersion");
        });
    }

    [Test, Category("AC14"), Category("TP-046"), Category("TC-BRD-017")]
    public async Task Should_CarryTheEpicTitleAndNoStack_When_AnIssueSitsUnderAnEpicWithoutOne()
    {
        var epic = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Checkout", typeName: "Epic");
        var child = await Stage.CreateAsync(World.Yard, "Story", "Under the epic", ("parentKey", epic));
        await Stage.PutInStatusAsync(child, await Stage.StatusAsync(World.Yard, IssueStatusRole.WORKING));
        var loose = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Loose");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var under = await moves.CardAsync(child);
        var without = await moves.CardAsync(loose);

        Assert.Multiple(() =>
        {
            Assert.That(under.EpicTitle, Is.EqualTo("Checkout"), "epicTitle under an epic");
            Assert.That(under.Stack, Is.Null, "stack of an issue with none");
            Assert.That(without.EpicTitle, Is.Null, "epicTitle with no epic");
        });
    }

    [Test, Category("AC15"), Category("TP-149"), Category("TC-BRD-093")]
    public async Task Should_StillServeOpenReleasesAndDrawTheGroups_When_TheDoneStatusAndTheInReleaseColumnAreRenamed()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Renamed around me", World.Yard.Backend, Placement.Included);
        var doneId = await Stage.StatusAsync(World.Yard, IssueStatusRole.DONE);
        var workflow = await Stage.WorkflowAsync(World.Yard);
        await Stage.SaveWorkflowAsync(World.Yard, workflow.WithStatusNamed(doneId, "Shipped"));
        var building = await Stage.BuildingAsync(World.Yard);
        var board = await ManagerBoards.GetAsync(building.Id, Cancellation);
        await ManagerBoards.UpdateAsync(board.Id, board.AsInput().WithColumnNamed(building.Column(IssueStatusRole.DONE), "Released"), Cancellation);

        var contents = await MemberBoards.CardsAsync(board.Id, Cancellation);

        var card = CardsOf(contents).Single(candidate => candidate.Key == key);
        Assert.Multiple(() =>
        {
            Assert.That(
                contents.OpenReleases.Select(release => (release.StackName, release.Version)),
                Is.EqualTo(new[] { ("Backend", "1.1.0"), ("Frontend", "2.0.0") }));
            Assert.That(card.ColumnId, Is.EqualTo(building.Column(IssueStatusRole.DONE)), "the card's column");
            Assert.That(card.ReleaseVersion, Is.EqualTo("1.1.0"), "the card's group");
        });
    }

    [Test, Category("AC4"), Category("AC9"), Category("TP-047"), Category("TC-BRD-017")]
    public async Task Should_SortCardsByRankWithinAColumn()
    {
        var first = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "First filed");
        var second = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Second filed");
        var third = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Third filed");
        await MemberIssues.RankBeforeRawAsync(third, first, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);
        var column = moves.Board.Column(IssueStatusRole.TO_DO);

        var cards = CardsOf(await MemberBoards.CardsAsync(moves.Board.Id, Cancellation)).Where(card => card.ColumnId == column);

        Assert.That(cards.OrderBy(card => card.Rank, StringComparer.Ordinal).Select(card => card.Key), Is.EqualTo(new[] { third, first, second }));
    }

    [Test, Category("AC6"), Category("AC7"), Category("TP-092"), Category("TC-BRD-040")]
    public async Task Should_NameEachGroupsStackAndRelease_When_TwoStacksEachHoldAnIncludedIssue()
    {
        var backend = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "In Backend", World.Yard.Backend, Placement.Included);
        var frontend = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "In Frontend", World.Yard.Frontend, Placement.Included);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var backendCard = await moves.CardAsync(backend);
        var frontendCard = await moves.CardAsync(frontend);

        Assert.Multiple(() =>
        {
            Assert.That((backendCard.Stack?.Name, backendCard.ReleaseVersion), Is.EqualTo(("Backend", "1.1.0")), backend);
            Assert.That((frontendCard.Stack?.Name, frontendCard.ReleaseVersion), Is.EqualTo(("Frontend", "2.0.0")), frontend);
        });
    }
}
