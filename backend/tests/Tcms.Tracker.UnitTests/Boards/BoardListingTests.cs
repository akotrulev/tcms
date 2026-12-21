using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>Which issues a board lists (plan 037 §2): its kind, the Done window and the open releases it offers.</summary>
[TestFixture]
public sealed class BoardListingTests
{
    private static readonly DateOnly Today = new(2026, 7, 10);

    private static bool Lists(
        BoardKind kind,
        IssueLevel level = IssueLevel.STORY,
        bool needsRefinement = false,
        IssueStatusKind statusKind = IssueStatusKind.IN_PROGRESS,
        ReleaseStatus? release = null,
        int enteredDaysAgo = 0) =>
        BoardListing.Lists(kind, level, needsRefinement, statusKind, release, Today.AddDays(-enteredDaysAgo), Today);

    [TestCase(IssueLevel.EPIC, false)]
    [TestCase(IssueLevel.STORY, true)]
    [TestCase(IssueLevel.TASK, true)]
    public void Should_ListEveryLevelButEpics_When_TheBoardIsBuilding(IssueLevel level, bool listed) =>
        Assert.That(Lists(BoardKind.BUILDING, level), Is.EqualTo(listed));

    [TestCase(IssueLevel.EPIC, true, true)]
    [TestCase(IssueLevel.STORY, true, true)]
    [TestCase(IssueLevel.TASK, false, false)]
    [TestCase(IssueLevel.TASK, true, true)]
    public void Should_ListTheTypesThatNeedRefinement_When_TheBoardIsRefinement(IssueLevel level, bool needs, bool listed) =>
        Assert.That(Lists(BoardKind.REFINEMENT, level, needs), Is.EqualTo(listed));

    [TestCase(0, true)]
    [TestCase(13, true)]
    [TestCase(14, true)]
    [TestCase(15, false)]
    [TestCase(40, false)]
    public void Should_ListFinishedWorkInNoRelease_ForFourteenDaysFromEntry(int daysAgo, bool listed) =>
        Assert.That(Lists(BoardKind.BUILDING, statusKind: IssueStatusKind.DONE, enteredDaysAgo: daysAgo), Is.EqualTo(listed));

    [TestCase(ReleaseStatus.OPEN, 90, true)]
    [TestCase(ReleaseStatus.CUT, 0, false)]
    [TestCase(ReleaseStatus.CLOSED, 0, false)]
    public void Should_ListFinishedWorkOfAnOpenReleaseWhateverItsAge(ReleaseStatus release, int daysAgo, bool listed) =>
        Assert.That(
            Lists(BoardKind.BUILDING, statusKind: IssueStatusKind.DONE, release: release, enteredDaysAgo: daysAgo), Is.EqualTo(listed));

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_StillListUnfinishedWork_When_ItsReleaseIsFrozen(ReleaseStatus release) =>
        Assert.That(Lists(BoardKind.BUILDING, release: release, enteredDaysAgo: 90), Is.True);

    [Test]
    public void Should_HideFinishedEpicsOfARefinementBoardToo_When_TheyAreOutsideTheWindow() =>
        Assert.That(
            Lists(BoardKind.REFINEMENT, IssueLevel.EPIC, true, IssueStatusKind.DONE, enteredDaysAgo: 20), Is.False);

    [TestCase(true, 2)]
    [TestCase(false, 0)]
    public void Should_OfferTheOpenReleasesOnlyWhereAColumnClaimsTheDoneRole(bool claims, int offered)
    {
        BoardOpenRelease[] active =
        [
            new(CardWorld.Id(1), CardWorld.Id(2), "Backend", "1.1.0"),
            new(CardWorld.Id(3), CardWorld.Id(4), "Frontend", "2.0.0"),
        ];

        Assert.That(BoardListing.OpenReleases(claims, active), Has.Count.EqualTo(offered));
    }
}
