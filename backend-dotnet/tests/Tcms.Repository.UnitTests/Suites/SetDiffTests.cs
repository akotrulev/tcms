using Tcms.Repository.Suites;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>
/// A reconcile touches only what changed: a row the suite has and still wants is in neither list, which is what keeps
/// <c>added_by</c> meaning "who first added this case".
/// </summary>
[TestFixture]
public sealed class SetDiffTests
{
    [Test]
    public void Should_ListWhatToDropAndWhatToAdd_When_TheSetsOverlap()
    {
        var diff = SetDiff<string>.Of(["smoke", "api", "ui"], ["api", "perf"]);

        Assert.Multiple(() =>
        {
            Assert.That(diff.Stale, Is.EqualTo(new[] { "smoke", "ui" }));
            Assert.That(diff.Added, Is.EqualTo(new[] { "perf" }));
        });
    }

    [Test]
    public void Should_ChangeNothing_When_TheSetsAreEqual()
    {
        var diff = SetDiff<string>.Of(["a", "b"], ["b", "a"]);

        Assert.Multiple(() =>
        {
            Assert.That(diff.Stale, Is.Empty);
            Assert.That(diff.Added, Is.Empty);
        });
    }

    [Test]
    public void Should_DropEverything_When_TheWantedListIsEmpty() =>
        Assert.That(SetDiff<string>.Of(["a", "b"], []).Stale, Is.EqualTo(new[] { "a", "b" }));

    [Test]
    public void Should_AddEverything_When_NothingIsStored() =>
        Assert.That(SetDiff<string>.Of([], ["a", "b"]).Added, Is.EqualTo(new[] { "a", "b" }));
}
