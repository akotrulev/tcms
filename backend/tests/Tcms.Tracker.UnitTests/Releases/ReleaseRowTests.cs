using Tcms.Http;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.UnitTests.Releases;

[TestFixture]
public sealed class ReleaseRowTests
{
    private static readonly DateTimeOffset Filed = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 7, 2, 9, 0, 0, TimeSpan.Zero);

    private static ReleaseRow Planned(string version = "1.9") =>
        ReleaseRow.Create(First, Second, Third, version, null, null, First, Filed);

    [Test]
    public void Should_DeriveItsSortKeyFromTheVersion_When_Created()
    {
        var release = Planned();

        Assert.Multiple(() =>
        {
            Assert.That(release.SortKey, Is.EqualTo(ReleaseSortKey.Of("1.9")));
            Assert.That(release.Status, Is.EqualTo("PLANNED"));
            Assert.That(release.LockVersion, Is.Zero);
        });
    }

    [Test]
    public void Should_ReDeriveTheSortKey_When_Renamed()
    {
        var release = Planned();

        release.Rename("1.10");

        Assert.Multiple(() =>
        {
            Assert.That(release.Version, Is.EqualTo("1.10"));
            Assert.That(release.SortKey, Is.EqualTo(ReleaseSortKey.Of("1.10")));
        });
    }

    [Test]
    public void Should_RefuseABlankName_When_Renamed()
    {
        var release = Planned();

        Assert.Throws<ArgumentException>(() => release.Rename("  "));
    }

    [Test]
    public void Should_MoveTheVersionOnceAndStampTheEditor_When_Revised()
    {
        var release = Planned();

        release.Revise("Checkout", new DateOnly(2026, 9, 18), Second, Later);

        Assert.Multiple(() =>
        {
            Assert.That(release.LockVersion, Is.EqualTo(1));
            Assert.That(release.UpdatedBy, Is.EqualTo(Second));
            Assert.That(release.UpdatedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(release.CreatedAt, Is.EqualTo(Filed.UtcDateTime));
        });
    }

    [Test]
    public void Should_StampTheShipment_When_APlannedReleaseIsPublished()
    {
        var release = Planned();

        var published = release.Publish(Second, Later);

        Assert.Multiple(() =>
        {
            Assert.That(published, Is.True);
            Assert.That(release.Status, Is.EqualTo("RELEASED"));
            Assert.That(release.ReleasedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(release.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_WriteNothing_When_AReleasedOneIsPublishedAgain()
    {
        var release = Planned();
        release.Publish(First, Filed);

        var again = release.Publish(Second, Later);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.False);
            Assert.That(release.ReleasedAt, Is.EqualTo(Filed.UtcDateTime));
            Assert.That(release.UpdatedBy, Is.EqualTo(First));
            Assert.That(release.LockVersion, Is.EqualTo(1));
        });
    }
}
