using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using BoardColumnStatusRow = Tcms.Tracker.Persistence.BoardColumnStatus;
using BoardRow = Tcms.Tracker.Persistence.Board;
using static Tcms.Tracker.UnitTests.Boards.CardWorld;

namespace Tcms.Tracker.UnitTests.Boards;

[TestFixture]
public sealed class BoardScopeTests
{
    private static readonly BoardRow Dev = BoardRow.Create(Id(60), default, default, "Dev", SwimlaneBy.NONE, 0);
    private static readonly BoardRow Qa = BoardRow.Create(Id(61), default, default, "QA", SwimlaneBy.NONE, 1);

    [Test]
    public void Should_SplitTheClaimsBetweenThisBoardAndTheOthers()
    {
        var scope = BoardScope.Of(
            Dev.Id,
            [Dev, Qa],
            [
                BoardColumnStatusRow.Claim(default, Dev.Id, Id(50), New),
                BoardColumnStatusRow.Claim(default, Qa.Id, Id(51), Done),
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(scope.ClaimedHere, Is.EquivalentTo(new[] { New }));
            Assert.That(scope.Others.Select(other => other.BoardName), Is.EqualTo(new[] { "QA" }));
            Assert.That(scope.Others[0].StatusIds, Is.EquivalentTo(new[] { Done }));
        });
    }
}
