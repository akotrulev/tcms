using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tracker.Boards;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// A card dropped into a column: which status it takes, what a WIP limit reports, and that one status lands it in the matching column
/// of every board. Ports the Java <c>tracker.board.BoardMoveServiceTest</c> (plan 030 Q2).
/// </summary>
[TestFixture]
public sealed class BoardMoveServiceTests : InProcessTest
{
    private Guid company;
    private Guid project;
    private BoardFlow boards = null!;
    private IssueRows issues = null!;
    private TrackerProbe rows = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "MOVE", "Board Move Project", Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [project], Cancellation);
        boards = new BoardFlow(new TrackerServices(App, company), manager, project, Cancellation);
        issues = new IssueRows(Seed, company, project, "MOVE", Cancellation);
        rows = new TrackerProbe(Postgres.OwnerConnectionString);
    }

    private static Guid ColumnOf(BoardContents contents, string key) =>
        contents.Lanes.SelectMany(lane => lane.Cards).Single(card => card.Key == key).ColumnId;

    private Task<string> StatusOfAsync(string key) => rows.StatusNameOfAsync(company, key, Cancellation);

    [Test]
    public async Task Should_TakeTheColumnsDefault_When_DroppedIntoAColumnClaimingSeveralStatuses()
    {
        var board = await boards.CoarseBoardAsync();
        var key = await issues.StoryAsync("a story to fly");
        await boards.WalkToAsync(key, "To do");

        var result = await boards.MovedAsync(board, key, await boards.ColumnIdAsync(board, "In flight"));

        var stored = await StatusOfAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(result.Card.Status.Name, Is.EqualTo("Working"));
            Assert.That(stored, Is.EqualTo("Working"));
        });
    }

    [Test]
    public async Task Should_KeepItsStatus_When_TheColumnAlreadyClaimsIt()
    {
        var board = await boards.CoarseBoardAsync();
        var key = await issues.StoryAsync("a story in review");
        await boards.WalkToAsync(key, "In review");
        var inFlight = await boards.ColumnIdAsync(board, "In flight");

        var result = await boards.MovedAsync(board, key, inFlight);

        var stored = await StatusOfAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(stored, Is.EqualTo("In review"), "not walked back to the column's default");
            Assert.That(result.Card.Status.Name, Is.EqualTo("In review"));
            Assert.That(result.Card.ColumnId, Is.EqualTo(inFlight));
        });
    }

    [Test]
    public async Task Should_MoveAndReportTheBreach_When_TheDropGoesOverTheWipLimit()
    {
        var board = await boards.PerStatusBoardAsync("Limited", limitedColumn: "Refining", limit: 1);
        var first = await issues.StoryAsync("first in flight");
        var second = await issues.StoryAsync("second in flight");
        var refining = await boards.ColumnIdAsync(board, "Refining");
        await boards.MovedAsync(board, first, refining);

        var result = await boards.MovedAsync(board, second, refining);

        var stored = await StatusOfAsync(second);
        Assert.Multiple(() =>
        {
            Assert.That(stored, Is.EqualTo("Refining"), "a limit is reported, not enforced");
            Assert.That(result.Breach?.Count, Is.EqualTo(2));
            Assert.That(result.Breach?.Limit, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_ReportNoBreach_When_TheColumnIsExactlyAtItsLimit()
    {
        var board = await boards.PerStatusBoardAsync("Limited", limitedColumn: "Refining", limit: 2);
        var first = await issues.StoryAsync("first in flight");
        var second = await issues.StoryAsync("second in flight");
        var refining = await boards.ColumnIdAsync(board, "Refining");
        await boards.MovedAsync(board, first, refining);

        var result = await boards.MovedAsync(board, second, refining);

        var contents = await boards.ContentsAsync(board);
        Assert.Multiple(() =>
        {
            Assert.That(result.Breach, Is.Null);
            Assert.That(contents.Breaches, Is.Empty);
        });
    }

    [Test]
    public async Task Should_RefuseTheDrop_When_TheWorkflowForbidsTheMove()
    {
        var board = await boards.BoardIdAsync("Board");
        var key = await issues.StoryAsync("a backlog story");
        await Seed.RemoveIssueMoveAsync(company, project, "New", "Done", Cancellation);

        var gate = await boards.MoveAsync(board, key, await boards.ColumnIdAsync(board, "In release"));

        var refused = TrackerAnswers.Arm<BoardMoveOutcome.NotAllowed, BoardMoveOutcome>(gate);
        var stored = await StatusOfAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(refused.From, Is.EqualTo("New"));
            Assert.That(refused.To, Is.EqualTo("Done"));
            Assert.That(stored, Is.EqualTo("New"));
        });
    }

    [Test]
    public async Task Should_BeInTheMatchingColumnOfTheOtherBoard_When_ACardIsMoved()
    {
        var fine = await boards.PerStatusBoardAsync("Fine");
        var coarse = await boards.CoarseBoardAsync();
        var key = await issues.StoryAsync("a story on two boards");
        await boards.WalkToAsync(key, "Working");

        await boards.MovedAsync(fine, key, await boards.ColumnIdAsync(fine, "In review"));

        var onCoarse = ColumnOf(await boards.ContentsAsync(coarse), key);
        var onFine = ColumnOf(await boards.ContentsAsync(fine), key);
        var expected = (await boards.ColumnIdAsync(coarse, "In flight"), await boards.ColumnIdAsync(fine, "In review"));
        Assert.That((onCoarse, onFine), Is.EqualTo(expected));
    }

    [Test]
    public async Task Should_KeepItsLinkedCaseSummary_When_ACardIsMoved()
    {
        var board = await boards.PerStatusBoardAsync("Fine");
        var key = await issues.StoryAsync("a story with a case behind it");
        await issues.LinkAsync(key, (await issues.CaseLastSeenAsync("the total is right", "PASSED")).Id);
        var onTheBoard = (await boards.CardAsync(board, key)).LinkedCases;

        var afterTheDrag = await boards.MovedAsync(board, key, await boards.ColumnIdAsync(board, "Refining"));

        Assert.Multiple(() =>
        {
            Assert.That(onTheBoard, Is.EqualTo(new LinkedCasesSummary(total: 1, passing: 1, failing: 0, blocked: 0, notRun: 0)));
            Assert.That(afterTheDrag.Card.LinkedCases, Is.EqualTo(onTheBoard));
        });
    }
}
