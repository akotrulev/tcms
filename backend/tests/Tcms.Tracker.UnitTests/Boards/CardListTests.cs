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

        var breach = world.Cards().BreachOf(column, new Dictionary<Guid, Guid> { [Doing] = column.Id });

        Assert.That(breach, Is.EqualTo(over is { } count ? new WipBreach(column.Id, count, limit.GetValueOrDefault()) : null));
    }
}
