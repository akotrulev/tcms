using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using static Tcms.Tracker.UnitTests.Boards.CardWorld;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>The lanes of each axis: their order, their names and the catch-all, which is last.</summary>
[TestFixture]
public sealed class BoardLanesTests
{
    private static IReadOnlyList<BoardLane> LanesOf(CardWorld world, SwimlaneBy axis)
    {
        var facts = world.Cards();
        return BoardLanes.Of(axis, facts.Ordered.Select(issue => facts.CardOf(issue, Id(50), Everything)).ToList(), facts);
    }

    private static IEnumerable<string> Described(IReadOnlyList<BoardLane> lanes) =>
        lanes.Select(lane => $"{lane.Label}:{string.Join(',', lane.Cards.Select(card => card.Key))}");

    [Test]
    public void Should_PutEveryCardInOneUnkeyedLane_When_TheBoardHasNoAxis()
    {
        var world = new CardWorld();
        world.Add(Story);
        world.Add(Story);

        var lanes = LanesOf(world, SwimlaneBy.NONE);

        Assert.Multiple(() =>
        {
            Assert.That(Described(lanes), Is.EqualTo(new[] { "All work:ACME-1,ACME-2" }));
            Assert.That(lanes.Select(lane => lane.Key), Is.EqualTo(new string?[] { null }));
        });
    }

    [Test]
    public void Should_NameEpicLanesByTitleAndPutNoEpicLast()
    {
        var world = new CardWorld();
        var epic = world.Add(Epic);
        world.Add(Story, Done, epic);

        var lanes = LanesOf(world, SwimlaneBy.EPIC);

        Assert.Multiple(() =>
        {
            Assert.That(Described(lanes), Is.EqualTo(new[] { "issue 1:ACME-2", "No epic:ACME-1" }));
            Assert.That(lanes[0].Key, Is.EqualTo(epic.IssueKey));
            Assert.That(lanes[0].Completion.Percent, Is.EqualTo(100));
        });
    }

    [Test]
    public void Should_SortAssigneeLanesByNameIgnoringCase()
    {
        var world = new CardWorld();
        world.Person(Id(21), "zed");
        world.Person(Id(22), "Amy");
        world.Add(Story, assignee: Id(21));
        world.Add(Story, assignee: Id(22));
        world.Add(Story);

        var lanes = LanesOf(world, SwimlaneBy.ASSIGNEE);

        Assert.That(Described(lanes), Is.EqualTo(new[] { "Amy:ACME-2", "zed:ACME-1", "Unassigned:ACME-3" }));
    }

    [Test]
    public void Should_PutACardInALanePerLabel()
    {
        var world = new CardWorld();
        var both = world.Add(Story);
        world.Add(Story);
        world.Tag(both, Id(80), "blue");
        world.Tag(both, Id(81), "red");

        var lanes = LanesOf(world, SwimlaneBy.LABEL);

        Assert.That(Described(lanes), Is.EqualTo(new[] { "blue:ACME-1", "red:ACME-1", "No label:ACME-2" }));
    }

    [Test]
    public void Should_OrderPriorityLanesByUrgencyRatherThanName()
    {
        var world = new CardWorld();
        world.Add(Story, priority: Priority.LOW);
        world.Add(Story, priority: Priority.CRITICAL);
        world.Add(Story, priority: Priority.HIGH);

        var lanes = LanesOf(world, SwimlaneBy.PRIORITY);

        Assert.That(lanes.Select(lane => lane.Label), Is.EqualTo(new[] { "CRITICAL", "HIGH", "LOW" }));
    }

    [Test]
    public void Should_PutWorkWithNoReleaseInTheUnscheduledLane()
    {
        var world = new CardWorld();
        world.Release(Id(90), "2.4");
        world.Add(Story, release: Id(90));
        world.Add(Story);

        var lanes = LanesOf(world, SwimlaneBy.RELEASE);

        Assert.That(Described(lanes), Is.EqualTo(new[] { "2.4:ACME-1", "Unscheduled:ACME-2" }));
    }

    [Test]
    public void Should_AnswerNoLane_When_AKeyedBoardHasNoCards() =>
        Assert.That(LanesOf(new CardWorld(), SwimlaneBy.EPIC), Is.Empty);
}
