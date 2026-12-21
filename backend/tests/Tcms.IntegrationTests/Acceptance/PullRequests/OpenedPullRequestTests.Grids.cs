using Tcms.IntegrationTests.Acceptance.Board;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>TD2's W-S1 (opened, reopened or readied) and W-S2 (opened or reopened as a draft): every status against every second link, each cell its own row.</summary>
public sealed partial class OpenedPullRequestTests
{
    [TestCaseSource(typeof(StateGridTables), nameof(StateGridTables.WS1))]
    public async Task Should_LeaveTheCellOfWS1_When_APullRequestIsOpenedReopenedOrReadied(string status, string column, string code, GridChange change)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Grid.RunAsync(solo, hook, change, status, column);

        var expected = GridCell.Of(code, status, column);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.StatusAfter, Is.EqualTo(expected.Status), "status");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(expected.ReleaseGain), "release count");
            Assert.That(outcome.HeldLinks, Is.EqualTo(expected.HeldLinks), "held merges");
            Assert.That(outcome.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }

    [TestCaseSource(typeof(StateGridTables), nameof(StateGridTables.WS2))]
    public async Task Should_LeaveTheCellOfWS2_When_APullRequestIsOpenedOrReopenedAsADraft(string status, string column, string code, GridChange change)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Grid.RunAsync(solo, hook, change, status, column);

        var expected = GridCell.Of(code, status, column);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.StatusAfter, Is.EqualTo(expected.Status), "status");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(expected.ReleaseGain), "release count");
            Assert.That(outcome.HeldLinks, Is.EqualTo(expected.HeldLinks), "held merges");
            Assert.That(outcome.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }
}
