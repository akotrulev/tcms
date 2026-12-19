using Tcms.Http.Contract;
using BoardRow = Tcms.Tracker.Persistence.Board;

namespace Tcms.Tracker.UnitTests.Boards;

[TestFixture]
public sealed class BoardRowTests
{
    [Test]
    public void Should_MoveTheVersion_When_ARedefinitionChangesNothingOnTheBoardRow()
    {
        var board = BoardRow.Create(default, default, default, "Team", SwimlaneBy.NONE, 0);

        board.Redefine("Team", SwimlaneBy.NONE);

        Assert.That(board.LockVersion, Is.EqualTo(1));
    }
}
