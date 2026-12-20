using Tcms.Http;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.UnitTests.Releases;

[TestFixture]
public sealed class ReleaseRowTests
{
    private static readonly DateTimeOffset Filed = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 7, 2, 9, 0, 0, TimeSpan.Zero);

    private static readonly Guid Backend = new("a2000000-0000-4000-8000-000000000001");

    private static ReleaseRow Opened(string version = "1.9") =>
        ReleaseRow.Create(First, Second, Third, Backend, version, null, null, First, Filed);

    [Test]
    public void Should_DeriveItsSortKeyFromTheVersion_When_Created()
    {
        var release = Opened();

        Assert.Multiple(() =>
        {
            Assert.That(release.SortKey, Is.EqualTo(ReleaseSortKey.Of("1.9")));
            Assert.That(release.Status, Is.EqualTo("OPEN"));
            Assert.That(release.StackId, Is.EqualTo(Backend));
            Assert.That(release.LockVersion, Is.Zero);
        });
    }

    [Test]
    public void Should_ReDeriveTheSortKey_When_Renamed()
    {
        var release = Opened();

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
        var release = Opened();

        Assert.Throws<ArgumentException>(() => release.Rename("  "));
    }

    [Test]
    public void Should_MoveTheVersionOnceAndStampTheEditor_When_Revised()
    {
        var release = Opened();

        release.Revise("Checkout", new DateOnly(2026, 9, 18), Second, Later);

        Assert.Multiple(() =>
        {
            Assert.That(release.LockVersion, Is.EqualTo(1));
            Assert.That(release.UpdatedBy, Is.EqualTo(Second));
            Assert.That(release.UpdatedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(release.CreatedAt, Is.EqualTo(Filed.UtcDateTime));
        });
    }
}
