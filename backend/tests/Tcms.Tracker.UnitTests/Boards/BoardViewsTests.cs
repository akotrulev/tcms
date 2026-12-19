using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using BoardColumnRow = Tcms.Tracker.Persistence.BoardColumn;
using BoardColumnStatusRow = Tcms.Tracker.Persistence.BoardColumnStatus;
using BoardRow = Tcms.Tracker.Persistence.Board;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;

namespace Tcms.Tracker.UnitTests.Boards;

[TestFixture]
public sealed class BoardViewsTests
{
    private static readonly IssueStatusRow[] Statuses = [Status(First, "New"), Status(Second, "Done")];
    private static readonly BoardRow Team = BoardRow.Create(First, default, Third, "Team", SwimlaneBy.EPIC, 0);
    private static readonly BoardColumnRow Open = BoardColumnRow.Create(Second, default, First, "Open", 0, 3, First);

    [Test]
    public void Should_ListAColumnsStatusesInWorkflowOrder_When_TheyWereClaimedOutOfIt()
    {
        BoardColumnStatusRow[] claims =
        [
            BoardColumnStatusRow.Claim(default, First, Second, Second),
            BoardColumnStatusRow.Claim(default, First, Second, First),
        ];

        var view = BoardViews.Of(Team, [Open], claims, Statuses);

        Assert.Multiple(() =>
        {
            Assert.That(view.SwimlaneBy, Is.EqualTo(SwimlaneBy.EPIC));
            Assert.That(view.Columns.Single().Statuses.Select(status => status.Name), Is.EqualTo(new[] { "New", "Done" }));
            Assert.That((view.Columns[0].WipLimit, view.Columns[0].DefaultStatusId), Is.EqualTo(((int?)3, First)));
        });
    }

    [Test]
    public void Should_ReportTheStatusUncovered_When_NoBoardClaimsIt()
    {
        var matrix = BoardViews.Coverage(
            Third, Statuses, [Team], [Open], [BoardColumnStatusRow.Claim(default, First, Second, First)]);

        Assert.Multiple(() =>
        {
            Assert.That(matrix.Uncovered.Select(status => status.Name), Is.EqualTo(new[] { "Done" }));
            Assert.That(matrix.Rows[0].Claims.Single().ColumnName, Is.EqualTo("Open"));
            Assert.That(matrix.Rows[1].Claims, Is.Empty);
        });
    }

    [Test]
    public void Should_SkipTheClaim_When_ItsColumnWentBetweenTheTwoReads()
    {
        var matrix = BoardViews.Coverage(
            Third, Statuses, [Team], [], [BoardColumnStatusRow.Claim(default, First, Second, First)]);

        Assert.That(matrix.Uncovered.Select(status => status.Name), Is.EqualTo(new[] { "New", "Done" }));
    }
}
