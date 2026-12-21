using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using static Tcms.Tracker.UnitTests.Boards.CardWorld;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>What the card, move, backlog and rank routes answer for what their service says.</summary>
[TestFixture]
public sealed class CardRouteTests
{
    private static readonly DefaultHttpContext Caller = new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TcmsClaims.Subject, Reader.ToString())])),
    };

    private static readonly BoardCardParameters AnyCard = new(null, null, null, null, null, null, null);
    private static readonly BacklogParameters AnyRow = new(null, null, null, null, null, null, null, null);

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    [TestCase(null, 404)]
    [TestCase("saga", 400)]
    public async Task Should_AnswerAnUnreadableBoard(string? level, int status)
    {
        var cards = Substitute.For<IBoardCardService>();
        cards.ContentsAsync(Reader, Id(1), Arg.Any<BoardCardFilter>(), Arg.Any<CancellationToken>()).Returns((BoardContents?)null);

        var answer = await BoardCardEndpoints.CardsAsync(Id(1), AnyCard with { Level = level }, Caller, cards, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(status));
    }

    [Test]
    public async Task Should_Answer200_When_TheBoardIsReachable()
    {
        var cards = Substitute.For<IBoardCardService>();
        cards.ContentsAsync(Reader, Id(1), Arg.Any<BoardCardFilter>(), Arg.Any<CancellationToken>())
            .Returns(new BoardContents(Id(1), [], [], [], SwimlaneBy.NONE));

        var answer = await BoardCardEndpoints.CardsAsync(Id(1), AnyCard, Caller, cards, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(200));
    }

    [TestCase(null, 404)]
    [TestCase("saga", 400)]
    public async Task Should_AnswerAnUnreadableBacklog(string? level, int status)
    {
        var cards = Substitute.For<IBoardCardService>();
        cards.BacklogAsync(Reader, Id(1), Arg.Any<BoardCardFilter>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<BacklogRow>?)null);

        var answer = await BacklogEndpoints.BacklogAsync(Id(1), AnyRow with { Level = level }, Caller, cards, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(status));
    }

    [Test]
    public async Task Should_Answer200_When_TheBacklogIsReachable()
    {
        var cards = Substitute.For<IBoardCardService>();
        cards.BacklogAsync(Reader, Id(1), Arg.Any<BoardCardFilter>(), Arg.Any<CancellationToken>()).Returns([]);

        var answer = await BacklogEndpoints.BacklogAsync(Id(1), AnyRow, Caller, cards, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(200));
    }

    private static IEnumerable<TestCaseData> Moves()
    {
        yield return Move(new BoardMoveOutcome.NotAllowed("New", "Done"), 409, "from New to Done");
        yield return Move(new BoardMoveOutcome.CloseRefused("Ask somebody."), 409, "Ask somebody.");
        yield return Move(new BoardMoveOutcome.Stale(), 409, "issue");
        yield return Move(new BoardMoveOutcome.PlacementRefused("release-wrong-stack", "Another stack."), 422, "Another stack.");

        static TestCaseData Move(BoardMoveOutcome outcome, int status, string said) =>
            new TestCaseData(outcome, status, said).SetName($"Should_Answer{status}_When_TheMoveIs{outcome.GetType().Name}");
    }

    [TestCaseSource(nameof(Moves))]
    public void Should_AnswerARefusedMove(object outcome, int status, string said)
    {
        var answer = BoardCardEndpoints.Answer(new TrackerGate<BoardMoveOutcome>.Allowed((BoardMoveOutcome)outcome));

        var problem = (ProblemResult)answer;
        Assert.Multiple(() =>
        {
            Assert.That(problem.Problem.Status, Is.EqualTo(status));
            Assert.That(problem.Problem.Detail, Does.Contain(said));
        });
    }

    [Test]
    public void Should_NameStackIdInAnswer400_When_TheStackIsUnknown()
    {
        var answer = BoardCardEndpoints.Answer(new TrackerGate<BoardMoveOutcome>.Allowed(new BoardMoveOutcome.UnknownStack()));

        var problem = (ProblemResult)answer;
        Assert.Multiple(() =>
        {
            Assert.That(problem.Problem.Status, Is.EqualTo(400));
            Assert.That(problem.Problem.Errors, Does.ContainKey("stackId"));
        });
    }

    [Test]
    public void Should_AnswerTheCardMove_When_ItHappened()
    {
        var world = new CardWorld();
        var issue = world.Add(Story);
        var moved = new CardMoveResult(null, world.Cards().CardOf(issue, Id(50), Everything));

        var answer = BoardCardEndpoints.Answer(new TrackerGate<BoardMoveOutcome>.Allowed(new BoardMoveOutcome.Moved(moved)));

        Assert.That(StatusOf(answer), Is.EqualTo(200));
    }

    [Test]
    public async Task Should_HandTheStackToTheMover_When_TheMoveNamesOne()
    {
        var moves = Substitute.For<IBoardMoveService>();
        moves.MoveAsync(Reader, Id(1), "ACME-1", Id(2), Id(3), Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<BoardMoveOutcome>.Unreachable());

        var answer = await BoardCardEndpoints.MoveAsync(Id(1), "ACME-1", new(Id(2), Id(3)), Caller, moves, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(404));
        await moves.Received(1).MoveAsync(Reader, Id(1), "ACME-1", Id(2), Id(3), Arg.Any<CancellationToken>());
    }

    [TestCase(true)]
    [TestCase(false)]
    [TestCase(null)]
    public async Task Should_FilterTheBoardCardsByBlocked_When_ItIsGiven(bool? blocked)
    {
        var cards = Substitute.For<IBoardCardService>();
        cards.ContentsAsync(Reader, Id(1), Arg.Any<BoardCardFilter>(), Arg.Any<CancellationToken>())
            .Returns(new BoardContents(Id(1), [], [], [], SwimlaneBy.NONE));

        var answer = await BoardCardEndpoints.CardsAsync(
            Id(1), AnyCard with { Blocked = blocked }, Caller, cards, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(200));
        await cards.Received(1).ContentsAsync(
            Reader, Id(1), Arg.Is<BoardCardFilter>(filter => filter.Blocked == blocked), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_AskForNoColumn_When_TheBodyNamesNone()
    {
        var moves = Substitute.For<IBoardMoveService>();
        moves.MoveAsync(Reader, Id(1), "ACME-1", Guid.Empty, null, Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<BoardMoveOutcome>.Unreachable());

        var answer = await BoardCardEndpoints.MoveAsync(Id(1), "ACME-1", new(null, null), Caller, moves, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(404));
    }

    [Test]
    public void Should_RefuseAMoverWithoutTheKeyAndARankerWithoutTheirs()
    {
        var move = BoardCardEndpoints.Answer(new TrackerGate<BoardMoveOutcome>.Denied());
        var rank = RankEndpoints.Answer(new TrackerGate<RankOutcome>.Denied());

        Assert.Multiple(() =>
        {
            Assert.That(StatusOf(move), Is.EqualTo(403));
            Assert.That(StatusOf(rank), Is.EqualTo(403));
        });
    }

    private static IEnumerable<TestCaseData> Placements()
    {
        yield return Placement(new RankOutcome.Placed(new RankResult("ACME-1", "1", false)), 200);
        yield return Placement(new RankOutcome.Invalid(new Dictionary<string, IReadOnlyList<string>>()), 400);
        yield return Placement(new RankOutcome.Stale(), 409);

        static TestCaseData Placement(RankOutcome outcome, int status) =>
            new TestCaseData(outcome, status).SetName($"Should_Answer{status}_When_ThePlacementIs{outcome.GetType().Name}");
    }

    [TestCaseSource(nameof(Placements))]
    public void Should_AnswerAPlacement(object outcome, int status)
    {
        var answer = RankEndpoints.Answer(new TrackerGate<RankOutcome>.Allowed((RankOutcome)outcome));

        Assert.That(StatusOf(answer), Is.EqualTo(status));
    }

    [Test]
    public async Task Should_Answer404_When_TheRankedIssueIsUnreachable()
    {
        var ranks = Substitute.For<IRankService>();
        ranks.PlaceAsync(Reader, "ACME-1", Arg.Any<RankInput>(), Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<RankOutcome>.Unreachable());

        var answer = await RankEndpoints.RankAsync("ACME-1", new RankInput(null, null), Caller, ranks, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(404));
    }
}
