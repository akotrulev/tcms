using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.UnitTests.Releases;

[TestFixture]
public sealed class RoadmapLanesTests
{
    private static readonly DateOnly Day = new(2026, 9, 1);

    private static Roadmap Of(params EpicRow[] epics)
    {
        var release = ReleaseRow.Create(First, default, default, "2.4", null, Day, default, DateTimeOffset.UnixEpoch);
        return RoadmapLanes.Of(
            [release],
            epics,
            epics.ToDictionary(epic => epic.Id, _ => (int?)40),
            new Dictionary<Guid, ReleaseVerdict> { [First] = ReleaseVerdict.NOT_TESTED });
    }

    private static EpicRow Epic(string key, Guid? release, DateOnly? start = null, DateOnly? target = null) =>
        new(key == "E-1" ? Second : Third, key, "epic", start, target, release, "IN_PROGRESS");

    [Test]
    public void Should_DrawADatedEpicUnderItsRelease_When_ItHasOne()
    {
        var roadmap = Of(Epic("E-1", First, start: Day));

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Releases.Single().Epics.Select(epic => epic.Key), Is.EqualTo(new[] { "E-1" }));
            Assert.That(roadmap.Releases.Single().Epics.Single().CompletionPercent, Is.EqualTo(40));
            Assert.That(roadmap.Releases.Single().Verdict, Is.EqualTo(ReleaseVerdict.NOT_TESTED));
            Assert.That(roadmap.Unscheduled, Is.Empty);
        });
    }

    [Test]
    public void Should_ListItOnceAsUnscheduled_When_AReleasedEpicHasNoDates()
    {
        var roadmap = Of(Epic("E-1", First), Epic("E-2", null, target: Day));

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Unscheduled.Select(epic => epic.Key), Is.EqualTo(new[] { "E-1", "E-2" }));
            Assert.That(roadmap.Releases.Single().Epics, Is.Empty);
        });
    }
}
