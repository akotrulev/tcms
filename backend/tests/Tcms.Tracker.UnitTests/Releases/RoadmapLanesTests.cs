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

    private static Roadmap Of(params EpicRow[] epics)
    {
        var release = ReleaseRow.Create(First, default, default, Backend.Id, "2.4", null, Day, default, DateTimeOffset.UnixEpoch);
        return RoadmapLanes.Of(
            [Backend, Frontend],
            [release],
            epics,
            epics.ToDictionary(epic => epic.Id, _ => (int?)40),
            new Dictionary<Guid, ReleaseVerdict> { [First] = ReleaseVerdict.NOT_TESTED });
    }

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
    public void Should_ListEveryEpicAsUnscheduled_When_NoEpicCanBePlacedUnderARelease()
    {
        var roadmap = Of(Epic("E-1", start: Day), Epic("E-2", target: Day));

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Unscheduled.Select(epic => epic.Key), Is.EqualTo(new[] { "E-1", "E-2" }));
            Assert.That(roadmap.Unscheduled[0].CompletionPercent, Is.EqualTo(40));
            Assert.That(roadmap.Lanes[0].Releases.Single().Epics, Is.Empty);
        });
    }
}
