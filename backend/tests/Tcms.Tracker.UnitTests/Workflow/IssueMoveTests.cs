using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using Tcms.Tracker.UnitTests.Issues;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Workflow;

/// <summary><c>Issue.MoveTo</c>, the one move of a status.</summary>
[TestFixture]
public sealed class IssueMoveTests
{
    private static readonly IssueEdit Edit = new("A title", null, [], Priority.MEDIUM, null, null, null, null, null);

    private static DateTimeOffset At(int hours) => IssueRows.Filed.AddHours(hours);

    [Test]
    public void Should_KeepTheFirstDoneAt_When_AReopenedIssueIsClosedAgain()
    {
        var issue = IssueRows.Of(Edit, statusId: First);
        issue.MoveTo(Second, targetIsDone: true, IssuePlacement.None, default, At(1));
        issue.MoveTo(First, targetIsDone: false, IssuePlacement.None, default, At(2));

        issue.MoveTo(Second, targetIsDone: true, IssuePlacement.None, default, At(3));

        Assert.Multiple(() =>
        {
            Assert.That(issue.DoneAt, Is.EqualTo(At(1).UtcDateTime));
            Assert.That(issue.StatusEnteredAt, Is.EqualTo(At(3).UtcDateTime));
            Assert.That(issue.LockVersion, Is.EqualTo(3));
        });
    }

    [Test]
    public void Should_StampTheRelease_When_TheMoveCarriesAPlacementThatIncludes()
    {
        var issue = IssueRows.Of(Edit, statusId: First);
        var placement = new IssuePlacement(Second, Third, true);

        issue.MoveTo(Second, targetIsDone: true, placement, default, At(1));

        Assert.Multiple(() =>
        {
            Assert.That(IssuePlacement.Of(issue), Is.EqualTo(placement));
            Assert.That(issue.ReleaseIncludedAt, Is.EqualTo(At(1).UtcDateTime));
        });
    }

    [Test]
    public void Should_ClearTheStampAndKeepTheTarget_When_TheMoveCarriesAPlacementThatExcludes()
    {
        var issue = IssueRows.Of(Edit, statusId: First, placement: new IssuePlacement(Second, Third, true));

        issue.MoveTo(Second, targetIsDone: false, new IssuePlacement(Second, Third, false), default, At(1));

        Assert.Multiple(() =>
        {
            Assert.That(issue.ReleaseId, Is.EqualTo(Third));
            Assert.That(issue.ReleaseIncludedAt, Is.Null);
        });
    }
}
