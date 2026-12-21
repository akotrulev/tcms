using Tcms.IntegrationTests.Acceptance.Board;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>TD2's W-S3 to W-S8: converted to draft, closed, edited, merged into the default branch, merged elsewhere, and the fork's own changes; each cell its own row.</summary>
public sealed partial class SeveralPullRequestTests
{
    [TestCaseSource(typeof(StateGridTables), nameof(StateGridTables.WS3))]
    public async Task Should_LeaveTheCellOfWS3_When_APullRequestIsConvertedToDraft(string status, string column, string code, GridChange change)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Grid.RunAsync(solo, hook, change, status, column);

        var expected = GridCell.Of(code, status, column);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.StatusAfter, Is.EqualTo(expected.Status), "status");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(expected.ReleaseGain), "release count");
            Assert.That(outcome.ChangerHeld, Is.EqualTo(expected.ChangerHeld), "merge_held on the changing link");
            Assert.That(outcome.HeldLinks, Is.EqualTo(expected.HeldLinks), "held merges");
            Assert.That(outcome.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }

    [TestCaseSource(typeof(StateGridTables), nameof(StateGridTables.WS4))]
    public async Task Should_LeaveTheCellOfWS4_When_APullRequestIsClosedUnmerged(string status, string column, string code, GridChange change)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Grid.RunAsync(solo, hook, change, status, column);

        var expected = GridCell.Of(code, status, column);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.StatusAfter, Is.EqualTo(expected.Status), "status");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(expected.ReleaseGain), "release count");
            Assert.That(outcome.ChangerHeld, Is.EqualTo(expected.ChangerHeld), "merge_held on the changing link");
            Assert.That(outcome.HeldLinks, Is.EqualTo(expected.HeldLinks), "held merges");
            Assert.That(outcome.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }

    [TestCaseSource(typeof(StateGridTables), nameof(StateGridTables.WS5))]
    public async Task Should_LeaveTheCellOfWS5AndDropTheLink_When_ThePullRequestIsEditedSoItNoLongerNamesTheIssue(
        string status, string column, string code, GridChange change)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Grid.RunAsync(solo, hook, change, status, column);

        var expected = GridCell.Of(code, status, column);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.StatusAfter, Is.EqualTo(expected.Status), "status");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(expected.ReleaseGain), "release count");
            Assert.That(outcome.ChangerHeld, Is.EqualTo(expected.ChangerHeld), "merge_held on the changing link");
            Assert.That(outcome.HeldLinks, Is.EqualTo(expected.HeldLinks), "held merges");
            Assert.That(outcome.MergeWaiting, Is.Null, "mergeWaiting");
            Assert.That(outcome.Changer, Is.Null, "the edited pull request leaves the issue's list");
        });
    }

    [TestCaseSource(typeof(StateGridTables), nameof(StateGridTables.WS6))]
    public async Task Should_LeaveTheCellOfWS6_When_APullRequestIsMergedIntoTheDefaultBranch(string status, string column, string code, GridChange change)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Grid.RunAsync(solo, hook, change, status, column);

        var expected = GridCell.Of(code, status, column);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.StatusAfter, Is.EqualTo(expected.Status), "status");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(expected.ReleaseGain), "release count");
            Assert.That(outcome.ChangerHeld, Is.EqualTo(expected.ChangerHeld), "merge_held on the changing link");
            Assert.That(outcome.HeldLinks, Is.EqualTo(expected.HeldLinks), "held merges");
            Assert.That(outcome.MergeWaiting, Is.Null, "mergeWaiting");
        });
    }

    [TestCaseSource(typeof(StateGridTables), nameof(StateGridTables.WS7))]
    public async Task Should_LeaveTheCellOfWS7_When_APullRequestIsMergedIntoAnotherBranch(string status, string column, string code, GridChange change)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Grid.RunAsync(solo, hook, change, status, column);

        var expected = GridCell.Of(code, status, column);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.StatusAfter, Is.EqualTo(expected.Status), "status");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(expected.ReleaseGain), "release count");
            Assert.That(outcome.ChangerHeld, Is.EqualTo(expected.ChangerHeld), "merge_held on the changing link");
            Assert.That(outcome.HeldLinks, Is.EqualTo(expected.HeldLinks), "held merges");
            Assert.That(outcome.MergeWaiting, Is.Null, "mergeWaiting");
            Assert.That(outcome.Changer?.BaseBranch, Is.EqualTo("release/2"), "base_branch of the merged link");
        });
    }

    [TestCaseSource(typeof(StateGridTables), nameof(StateGridTables.WS8))]
    public async Task Should_LeaveTheRowOfWS8_When_TheChangingPullRequestIsFromAFork(
        string status, string column, string code, GridChange change, bool[] forkFlags)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var outcome = await Grid.RunAsync(solo, hook, change, status, column, fork: true);

        var expected = GridCell.Of(code, status, column);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.StatusAfter, Is.EqualTo(expected.Status), "status");
            Assert.That(outcome.ReleaseGain, Is.EqualTo(expected.ReleaseGain), "release count");
            Assert.That(outcome.ChangerHeld, Is.EqualTo(expected.ChangerHeld), "merge_held on the changing link");
            Assert.That(outcome.HeldLinks, Is.EqualTo(expected.HeldLinks), "held merges");
            Assert.That(outcome.MergeWaiting, Is.Null, "mergeWaiting");
            Assert.That(outcome.ChangerForkFlags, Is.EqualTo(forkFlags), "from_fork of the changing link");
        });
    }
}
