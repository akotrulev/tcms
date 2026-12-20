using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>What the board and label outcomes are on the wire, and what the board span calls them.</summary>
[TestFixture]
public sealed class BoardAnswerTests
{
    private static readonly Board View = new([], default, BoardKind.BUILDING, "Team", default, SwimlaneBy.NONE);

    private static (int? Status, string? Title, string? Detail) Read(IResult result)
    {
        var problem = (result as ProblemResult)?.Problem;
        return (((IStatusCodeHttpResult)result).StatusCode, problem?.Title, problem?.Detail);
    }

    private static TrackerGate<BoardConfigOutcome> Allowed(BoardConfigOutcome outcome) =>
        new TrackerGate<BoardConfigOutcome>.Allowed(outcome);

    private static IResult Label(LabelOutcome outcome, int written = 201) =>
        LabelEndpoints.Answer(new TrackerGate<LabelOutcome>.Allowed(outcome), written, "no");

    [Test]
    public void Should_AnswerTheStatusTheRouteAsksFor_When_ABoardIsWritten() =>
        Assert.Multiple(() =>
        {
            Assert.That(Read(BoardConfigEndpoints.Answer(Allowed(new BoardConfigOutcome.Written(View)), 201)).Status, Is.EqualTo(201));
            Assert.That(Read(BoardConfigEndpoints.Answer(Allowed(new BoardConfigOutcome.Deleted()), 200)).Status, Is.EqualTo(204));
        });

    [Test]
    public void Should_Answer409AskingForAReload_When_TheBoardWasSavedByAnotherWriter()
    {
        var answer = Read(BoardConfigEndpoints.Answer(Allowed(new BoardConfigOutcome.Stale()), 200));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Status, Is.EqualTo(409));
            Assert.That(answer.Detail, Does.StartWith("Reload the board"));
        });
    }

    [Test]
    public void Should_Answer422WithTheRefusal_When_TheBoardCannotBeStored() =>
        Assert.That(
            Read(BoardConfigEndpoints.Answer(Allowed(new BoardConfigOutcome.Unprocessable("A title", "Why.")), 200)),
            Is.EqualTo(((int?)422, "A title", "Why.")));

    [Test]
    public void Should_HideOrForbidTheBoard_When_TheGateRefuses() =>
        Assert.Multiple(() =>
        {
            Assert.That(
                Read(BoardConfigEndpoints.Answer(new TrackerGate<BoardConfigOutcome>.Denied(), 200)).Detail,
                Is.EqualTo("You do not have permission to configure this project's boards."));
            Assert.That(
                Read(BoardConfigEndpoints.Answer(new TrackerGate<BoardConfigOutcome>.Unreachable(), 200)).Status,
                Is.EqualTo(404));
        });

    [Test]
    public void Should_NameEachOutcome_When_TheWriteIsTraced()
    {
        TrackerGate<BoardConfigOutcome>[] gates =
        [
            Allowed(new BoardConfigOutcome.Written(View)),
            Allowed(new BoardConfigOutcome.Deleted()),
            Allowed(new BoardConfigOutcome.Stale()),
            Allowed(new BoardConfigOutcome.Unprocessable("t", "d")),
            new TrackerGate<BoardConfigOutcome>.Denied(),
            new TrackerGate<BoardConfigOutcome>.Unreachable(),
        ];

        Assert.That(
            gates.Select(BoardConfigService.OutcomeName),
            Is.EqualTo(new[] { "written", "deleted", "stale", "unprocessable", "denied", "unreachable" }));
    }

    [Test]
    public void Should_AnswerEachLabelOutcome_When_TheWriteIsAllowed()
    {
        var stored = new Label("label-1", default, "bug");

        Assert.Multiple(() =>
        {
            Assert.That(Read(Label(new LabelOutcome.Written(stored))).Status, Is.EqualTo(201));
            Assert.That(Read(Label(new LabelOutcome.Deleted())).Status, Is.EqualTo(204));
            Assert.That(Read(Label(new LabelOutcome.Replaced([stored]), 200)).Status, Is.EqualTo(200));
            Assert.That(Read(Label(new LabelOutcome.Invalid(new Dictionary<string, IReadOnlyList<string>>()))).Status, Is.EqualTo(400));
            Assert.That(Read(Label(new LabelOutcome.Duplicate("bug"))).Detail, Does.Contain("already has a label called bug"));
        });
    }

    [Test]
    public void Should_HideOrForbidTheLabel_When_TheGateRefuses() =>
        Assert.Multiple(() =>
        {
            Assert.That(
                Read(LabelEndpoints.Answer(new TrackerGate<LabelOutcome>.Denied(), 200, "Not yours.")),
                Is.EqualTo(((int?)403, "Not allowed", "Not yours.")));
            Assert.That(Read(LabelEndpoints.Answer(new TrackerGate<LabelOutcome>.Unreachable(), 200, "no")).Status, Is.EqualTo(404));
        });
}
