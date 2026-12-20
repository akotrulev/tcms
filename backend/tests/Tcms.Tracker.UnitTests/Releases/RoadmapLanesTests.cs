using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.UnitTests.Releases;

[TestFixture]
public sealed class RoadmapLanesTests
{
    private static readonly DateOnly Day = new(2026, 9, 1);
    private static readonly StackRef Backend = new(Second, "Backend");
    private static readonly StackRef Frontend = new(Third, "Frontend");

    private static Roadmap Of(params EpicRow[] epics) => Of(epics, []);

    private static Roadmap Of(IReadOnlyList<EpicRow> epics, IReadOnlyList<EpicPlacement> placements) =>
        Drawn(ReleaseRow.Create(First, default, default, Backend.Id, "2.4", null, Day, default, DateTimeOffset.UnixEpoch), epics, placements);

    private static Roadmap Drawn(ReleaseRow release, IReadOnlyList<EpicRow> epics, IReadOnlyList<EpicPlacement> placements) =>
        RoadmapLanes.Of(
            [Backend, Frontend],
            [release],
            epics,
            placements,
            epics.ToDictionary(epic => epic.Id, _ => (int?)40),
            new Dictionary<Guid, ReleaseVerdict> { [release.Id] = ReleaseVerdict.NOT_TESTED });

    private static EpicRow Epic(string key, DateOnly? start = null, DateOnly? target = null) =>
        new(key == "E-1" ? Second : Third, key, "epic", start, target, "IN_PROGRESS");

    [Test]
    public void Should_DrawOneLanePerStackInOrder_When_ThereAreTwo()
    {
        var roadmap = Of();

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Lanes.Select(lane => lane.Stack.Name), Is.EqualTo(new[] { "Backend", "Frontend" }));
            Assert.That(roadmap.Lanes[0].Releases.Select(release => release.Version), Is.EqualTo(new[] { "2.4" }));
            Assert.That(roadmap.Lanes[1].Releases, Is.Empty);
        });
    }

    [Test]
    public void Should_DrawAnOpenReleaseAtItsTargetDate_When_ItHasOne()
    {
        var drawn = Of().Lanes[0].Releases.Single();

        Assert.Multiple(() =>
        {
            Assert.That(drawn.Status, Is.EqualTo(ReleaseStatus.OPEN));
            Assert.That(drawn.Date, Is.EqualTo(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero)));
            Assert.That(drawn.Verdict, Is.EqualTo(ReleaseVerdict.NOT_TESTED));
        });
    }

    [Test]
    public void Should_ListEveryEpicAsUnscheduled_When_NoDescendantIsInAnyRelease()
    {
        var roadmap = Of(Epic("E-1", start: Day), Epic("E-2", target: Day));

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Unscheduled.Select(epic => epic.Key), Is.EqualTo(new[] { "E-1", "E-2" }));
            Assert.That(roadmap.Unscheduled[0].CompletionPercent, Is.EqualTo(40));
            Assert.That(roadmap.Lanes[0].Releases.Single().Epics, Is.Empty);
        });
    }

    [Test]
    public void Should_ListAnEpicUnderTheReleaseItsDescendantIsIn_And_NotAsUnscheduled()
    {
        var roadmap = Of([Epic("E-1"), Epic("E-2")], [new EpicPlacement(Second, First)]);

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Lanes[0].Releases.Single().Epics.Select(epic => epic.Key), Is.EqualTo(new[] { "E-1" }));
            Assert.That(roadmap.Unscheduled.Select(epic => epic.Key), Is.EqualTo(new[] { "E-2" }));
        });
    }

    [Test]
    public void Should_ListAnEpicUnderEveryReleaseItsDescendantsAreIn_When_TheyAreSpread()
    {
        var other = ReleaseRow.Create(Third, default, default, Backend.Id, "2.5", null, null, default, DateTimeOffset.UnixEpoch);
        var epics = new[] { Epic("E-1") };
        var roadmap = RoadmapLanes.Of(
            [Backend],
            [ReleaseRow.Create(First, default, default, Backend.Id, "2.4", null, Day, default, DateTimeOffset.UnixEpoch), other],
            epics,
            [new EpicPlacement(Second, First), new EpicPlacement(Second, Third)],
            new Dictionary<Guid, int?> { [Second] = 10 },
            new Dictionary<Guid, ReleaseVerdict> { [First] = ReleaseVerdict.NOT_TESTED, [Third] = ReleaseVerdict.NOT_TESTED });

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Lanes[0].Releases.Select(release => release.Epics.Count), Is.EqualTo(new[] { 1, 1 }));
            Assert.That(roadmap.Unscheduled, Is.Empty);
        });
    }

    [Test]
    public void Should_DrawAnOpenReleaseWithNoDateWithoutOne_When_ItHasNoTargetDate()
    {
        var undated = ReleaseRow.Create(First, default, default, Backend.Id, "2.4", null, null, default, DateTimeOffset.UnixEpoch);

        Assert.That(Drawn(undated, [], []).Lanes[0].Releases.Single().Date, Is.Null);
    }

    [Test]
    public void Should_DrawAClosedReleaseAtItsClosedTime_When_ItWasImported()
    {
        var closed = ReleaseRow.ImportedClosed(
            First, default, default, Backend.Id, "0.9", default, new DateTimeOffset(2026, 3, 4, 10, 0, 0, TimeSpan.Zero));

        var drawn = Drawn(closed, [], []).Lanes[0].Releases.Single();

        Assert.Multiple(() =>
        {
            Assert.That(drawn.Status, Is.EqualTo(ReleaseStatus.CLOSED));
            Assert.That(drawn.Date, Is.EqualTo(new DateTimeOffset(2026, 3, 4, 10, 0, 0, TimeSpan.Zero)));
        });
    }
}
