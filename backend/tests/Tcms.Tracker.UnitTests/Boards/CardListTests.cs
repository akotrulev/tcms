using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using BoardColumnRow = Tcms.Tracker.Persistence.BoardColumn;
using static Tcms.Tracker.UnitTests.Boards.CardWorld;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>The order, the filter, the backlog and the WIP count over a project's cards.</summary>
[TestFixture]
public sealed class CardListTests
{
    private static readonly Guid Red = Id(80);

    [Test]
    public void Should_OrderByRank_When_CardsWereMadeInAnotherOrder()
    {
        var world = new CardWorld();
        var late = world.Add(Story, rank: 2000);
        var early = world.Add(Story, rank: 1000);

        Assert.That(world.Cards().Ordered, Is.EqualTo(new[] { early, late }));
    }

    [Test]
    public void Should_BreakATiedRankById_When_TwoIssuesShareIt()
    {
        var world = new CardWorld();
        var first = world.Add(Story, rank: 1000);
        var second = world.Add(Story, rank: 1000);

        Assert.That(world.Cards().Ordered, Is.EqualTo(new[] { first, second }));
    }

    private static IEnumerable<TestCaseData> Filters()
    {
        yield return new TestCaseData(BoardCardFilter.None, true).SetName("Should_Keep_When_NothingIsFiltered");
        yield return new TestCaseData(BoardCardFilter.None with { Level = IssueLevel.STORY }, true).SetName("Should_Keep_ItsLevel");
        yield return new TestCaseData(BoardCardFilter.None with { Level = IssueLevel.TASK }, false).SetName("Should_Drop_OtherLevel");
        yield return new TestCaseData(BoardCardFilter.None with { AssigneeIds = [Id(21), Reader] }, true)
            .SetName("Should_Keep_AnyOfTheAssignees");
        yield return new TestCaseData(BoardCardFilter.None with { AssigneeIds = [Id(21)] }, false)
            .SetName("Should_Drop_AnotherAssignee");
        yield return new TestCaseData(BoardCardFilter.None with { Priorities = [Priority.HIGH] }, true)
            .SetName("Should_Keep_ItsPriority");
        yield return new TestCaseData(BoardCardFilter.None with { Priorities = [Priority.LOW] }, false)
            .SetName("Should_Drop_AnotherPriority");
        yield return new TestCaseData(BoardCardFilter.None with { LabelIds = [Red] }, true).SetName("Should_Keep_ItsLabel");
        yield return new TestCaseData(BoardCardFilter.None with { LabelIds = [Id(81)] }, false).SetName("Should_Drop_AnotherLabel");
        yield return new TestCaseData(BoardCardFilter.None with { ReleaseId = Id(90) }, true).SetName("Should_Keep_ItsRelease");
        yield return new TestCaseData(BoardCardFilter.None with { ReleaseId = Id(91) }, false).SetName("Should_Drop_AnotherRelease");
        yield return new TestCaseData(BoardCardFilter.None with { Unscheduled = true }, false).SetName("Should_Drop_ScheduledWork");
        yield return new TestCaseData(BoardCardFilter.None with { Unparented = true }, false).SetName("Should_Drop_WorkUnderAnEpic");
        yield return new TestCaseData(BoardCardFilter.None with { EpicKey = "ACME-1" }, true).SetName("Should_Keep_ItsEpic");
        yield return new TestCaseData(BoardCardFilter.None with { EpicKey = "ACME-9" }, false).SetName("Should_Drop_AnotherEpic");
    }

    [TestCaseSource(nameof(Filters))]
    public void Should_Filter(BoardCardFilter filter, bool kept)
    {
        var world = new CardWorld();
        var epic = world.Add(Epic);
        var story = world.Add(Story, parent: epic, assignee: Reader, priority: Priority.HIGH, release: Id(90));
        world.Tag(story, Red, "red");

        Assert.That(world.Cards().Matches(story, filter), Is.EqualTo(kept));
    }

    [Test]
    public void Should_NumberUnfinishedStoriesFromOneWithoutEpics_When_TheBacklogIsRead()
    {
        var world = new CardWorld();
        world.Release(Id(90), "2.4");
        var epic = world.Add(Epic);
        world.Add(Story, Done, epic);
        var first = world.Add(Story, parent: epic, release: Id(90));
        var second = world.Add(Story);

        var rows = world.Cards().Backlog(BoardCardFilter.None);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Key), Is.EqualTo(new[] { first.IssueKey, second.IssueKey }));
            Assert.That(rows.Select(row => row.Position), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(rows.Select(row => row.EpicKey), Is.EqualTo(new[] { epic.IssueKey, null }));
            Assert.That(rows.Select(row => row.Release?.Version), Is.EqualTo(new[] { "2.4", null }));
        });
    }

    [TestCase(1, 2)]
    [TestCase(2, null)]
    [TestCase(null, null)]
    public void Should_ReportABreachOnlyOverTheLimit(int? limit, int? over)
    {
        var world = new CardWorld();
        world.Add(Story, Doing);
        world.Add(Story, Doing);
        world.Add(Story, New);
        var column = BoardColumnRow.Create(Id(50), default, default, "In flight", 0, limit, Doing);

        var breach = world.Cards().BreachOf(column, new Dictionary<Guid, Guid> { [Doing] = column.Id }, BoardKind.BUILDING);

        Assert.That(breach, Is.EqualTo(over is { } count ? new WipBreach(column.Id, count, limit.GetValueOrDefault()) : null));
    }

    private static readonly DateTimeOffset FourteenDaysAgo = new(2026, 6, 26, 8, 0, 0, TimeSpan.Zero);

    private static List<IssueRow> Listed(CardWorld world, BoardKind kind) =>
        world.Cards().Ordered.Where(issue => world.Cards().IsListedOn(issue, kind)).ToList();

    [Test]
    public void Should_ListNoEpic_When_TheBoardIsBuilding()
    {
        var world = new CardWorld();
        world.Add(Epic, Doing);
        var story = world.Add(Story, Doing);

        Assert.That(Listed(world, BoardKind.BUILDING), Is.EqualTo(new[] { story }));
    }

    [Test]
    public void Should_ListNothing_When_NoTypeNeedsRefinement()
    {
        var world = new CardWorld();
        world.Add(Story, New);

        Assert.That(Listed(world, BoardKind.REFINEMENT), Is.Empty);
    }

    [Test]
    public void Should_ReadTheDoneWindowFromTheLastEntryIntoTheStatus()
    {
        var world = new CardWorld();
        var recent = world.Add(Story, Done, enteredStatus: FourteenDaysAgo);
        world.Add(Story, Done, enteredStatus: FourteenDaysAgo.AddDays(-1));
        var open = world.Add(Story, Doing, enteredStatus: FourteenDaysAgo.AddDays(-30));

        Assert.That(Listed(world, BoardKind.BUILDING), Is.EqualTo(new[] { recent, open }));
    }

    [TestCase(ReleaseStatus.OPEN, true)]
    [TestCase(ReleaseStatus.CUT, false)]
    [TestCase(ReleaseStatus.CLOSED, false)]
    public void Should_ListFinishedWorkOfAReleaseOnlyWhileItIsOpen(ReleaseStatus status, bool listed)
    {
        var world = new CardWorld();
        world.Release(Id(61), "1.1.0", status);
        world.Add(Story, Done, release: Id(61), stack: Id(60), included: true, enteredStatus: FourteenDaysAgo.AddDays(-30));

        Assert.That(Listed(world, BoardKind.BUILDING), Has.Count.EqualTo(listed ? 1 : 0));
    }

    [Test]
    public void Should_NotCountAnEpicAgainstAColumnsLimit_When_TheBoardDoesNotListIt()
    {
        var world = new CardWorld();
        world.Add(Epic, Doing);
        world.Add(Story, Doing);
        var column = BoardColumnRow.Create(Id(50), default, default, "In flight", 0, 1, Doing);

        var breach = world.Cards().BreachOf(column, new Dictionary<Guid, Guid> { [Doing] = column.Id }, BoardKind.BUILDING);

        Assert.That(breach, Is.Null);
    }

    [TestCase(true, 0)]
    [TestCase(false, 2)]
    [TestCase(null, 2)]
    public void Should_KeepTheUnblockedCards_When_TheBlockedFilterIsFalse(bool? blocked, int kept)
    {
        var world = new CardWorld();
        var first = world.Add(Story, Doing);
        var second = world.Add(Story, Doing);
        var cards = world.Cards();

        var matched = new[] { first, second }.Count(issue => cards.Matches(issue, BoardCardFilter.None with { Blocked = blocked }));

        Assert.That(matched, Is.EqualTo(kept));
    }

    [Test]
    public void Should_OfferNoOpenRelease_When_NoColumnClaimsTheDoneRole()
    {
        var world = new CardWorld();
        world.Offer(Id(60), "Backend", Id(61), "1.1.0");

        Assert.That(world.Cards().OpenReleasesFor([New, Doing]), Is.Empty);
    }
}
