using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary><c>cutBy</c> on the two views of a release (plan 041).</summary>
[TestFixture]
public sealed class ReleaseViewTests
{
    private static readonly DateTimeOffset Filed = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly UserRef Manager = new(null, "Mara", "mara@acme.test", Second);
    private static readonly IReadOnlyDictionary<Guid, UserRef> People = new Dictionary<Guid, UserRef> { [Second] = Manager };

    private static ReleaseRow Opened() => ReleaseRow.Create(First, Second, Third, First, "2.4.0", null, null, First, Filed);

    private static ReleaseRow Cut()
    {
        var release = Opened();
        release.MarkCut(Second, Filed);
        return release;
    }

    private static ReleaseSummary SummaryOf(ReleaseRow release) => ReleaseService.SummaryOf(
        release, ("Web", 0, 1), new ReadinessSummary(null, null, false, 0, 0, 0, 0, default), People, testing: null);

    [Test]
    public void Should_NameWhoCutIt_When_TheReleaseIsViewed() =>
        Assert.That(ReleaseService.ViewOf(Cut(), ("Web", 0, 1), People, testing: null).CutBy, Is.EqualTo(Manager));

    [Test]
    public void Should_NameWhoCutIt_When_TheReleaseIsListed() => Assert.That(SummaryOf(Cut()).CutBy, Is.EqualTo(Manager));

    [Test]
    public void Should_NameNobody_When_TheReleaseIsOpen() =>
        Assert.That(ReleaseService.ViewOf(Opened(), ("Web", 0, 1), People, testing: null).CutBy, Is.Null);
}
