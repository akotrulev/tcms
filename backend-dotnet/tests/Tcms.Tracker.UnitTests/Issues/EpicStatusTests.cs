using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>The "ready to close" nudge. Ports the Java <c>tracker.EpicStatusTest</c>.</summary>
[TestFixture]
public sealed class EpicStatusTests
{
    private static CountedIssue Story(IssueStatusKind kind) => new(true, kind, null);

    private static CountedIssue Spike() => new(false, IssueStatusKind.NOT_STARTED, null);

    [Test]
    public void Should_Nudge_When_EveryCountedStoryIsDone() =>
        Assert.That(EpicStatus.AllStoriesDone([Story(IssueStatusKind.DONE), Story(IssueStatusKind.DONE)]), Is.True);

    [TestCase(IssueStatusKind.NOT_STARTED)]
    [TestCase(IssueStatusKind.IN_PROGRESS)]
    public void Should_NotNudge_When_OneStoryIsUnfinished(IssueStatusKind kind) =>
        Assert.That(EpicStatus.AllStoriesDone([Story(IssueStatusKind.DONE), Story(kind)]), Is.False);

    [Test]
    public void Should_NotNudge_When_TheEpicIsEmpty() => Assert.That(EpicStatus.AllStoriesDone([]), Is.False);

    [Test]
    public void Should_Nudge_When_OnlyASpikeIsUnfinished() =>
        Assert.That(EpicStatus.AllStoriesDone([Story(IssueStatusKind.DONE), Spike()]), Is.True);

    [Test]
    public void Should_NotNudge_When_TheEpicHoldsOnlySpikes() =>
        Assert.That(EpicStatus.AllStoriesDone([Spike(), Spike()]), Is.False);
}
