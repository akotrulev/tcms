using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

[TestFixture]
public sealed class PlacementHistoryTests
{
    private static readonly Guid Backend = new("37000000-0000-4000-8000-000000000001");
    private static readonly Guid Open = new("37000000-0000-4000-8000-0000000000a1");

    private static readonly StackFacts Facts = new(Backend, "Backend", false, new ReleaseSlot(Open, Backend, "1.1.0", ReleaseStatus.OPEN));

    private static IEnumerable<string> Actions(IssuePlacement before, IssuePlacement after) =>
        PlacementHistory.Entries("YRD-1", before, after, Facts).Select(entry => entry.Action);

    [Test]
    public void Should_WriteNothing_When_NothingChanged() =>
        Assert.That(Actions(new IssuePlacement(Backend, Open, true), new IssuePlacement(Backend, Open, true)), Is.Empty);

    [Test]
    public void Should_WriteStackTargetAndIncludeInOrder_When_AnUntaggedIssueIsIncluded() =>
        Assert.That(
            Actions(IssuePlacement.None, new IssuePlacement(Backend, Open, true)),
            Is.EqualTo(new[] { "issue.stack_set", "issue.release_targeted", "issue.release_included" }));

    [Test]
    public void Should_WriteExcluded_When_OnlyTheStampIsCleared() =>
        Assert.That(
            Actions(new IssuePlacement(Backend, Open, true), new IssuePlacement(Backend, Open, false)),
            Is.EqualTo(new[] { "issue.release_excluded" }));

    [Test]
    public void Should_WriteReleaseLeft_When_TheTargetIsCleared() =>
        Assert.That(
            Actions(new IssuePlacement(Backend, Open, false), new IssuePlacement(Backend, null, false)),
            Is.EqualTo(new[] { "issue.release_left" }));

    [Test]
    public void Should_NameTheStackAndTheVersion_When_TheyAreSet()
    {
        var entries = PlacementHistory.Entries("YRD-1", IssuePlacement.None, new IssuePlacement(Backend, Open, false), Facts);

        Assert.Multiple(() =>
        {
            Assert.That(entries[0].Changes["stack"]?.GetValue<string>(), Is.EqualTo("Backend"));
            Assert.That(entries[1].Changes["version"]?.GetValue<string>(), Is.EqualTo("1.1.0"));
        });
    }

    [Test]
    public void Should_LeaveTheStackNameNull_When_TheStackIsCleared()
    {
        var entries = PlacementHistory.Entries("YRD-1", new IssuePlacement(Backend, null, false), IssuePlacement.None, Facts);

        Assert.That(entries.Single().Changes["stack"], Is.Null);
    }
}
