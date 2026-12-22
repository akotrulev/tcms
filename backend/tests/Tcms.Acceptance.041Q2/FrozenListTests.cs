using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Acceptance.PullRequests;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>
/// A cut release's list does not change (spec <c>docs/specs/2026-12-20-cut-a-release-design.md</c>, AC8): nothing joins it, leaves it or
/// is deleted from it, a merge that arrives while the cut runs included.
/// </summary>
public sealed class FrozenListTests : PullRequestTest
{
    private AreaClient ManagerCuts => new(Api, World.Manager.Token);

    private AreaFrozenSeeder Frozen => new(Stage, Seed, World.Company, TargetNow, Cancellation);

    [Test, Category("AC8"), Category("TP-025")]
    public async Task Should_PutTheWorkInTheNewRelease_When_ADoneIssueIsIncludedAfterTheCut()
    {
        var yard = World.Yard;
        var shipped = await Stage.CardAsync(yard, IssueStatusRole.DONE, "Card form", yard.Backend, Placement.Included);
        var late = await Stage.CardAsync(yard, IssueStatusRole.DONE, "Card logo", yard.Backend, Placement.Tagged);
        var result = await ManagerCuts.CutAsShownAsync(yard.Backend.OpenRelease, Cancellation);

        await MemberIssues.IncludeAsync(late, Cancellation);

        var cut = await ManagerCuts.ContentsAsync(yard.Backend.OpenRelease, Cancellation);
        var next = await ManagerCuts.ContentsAsync(result.Next.Id, Cancellation);
        var placement = await StackRows.PlacementAsync(World.Company, late, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { shipped }), "the cut release's list");
            Assert.That(next.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { late }), "the new release's list");
            Assert.That(placement.ReleaseId, Is.EqualTo(result.Next.Id));
            Assert.That(placement.IncludedAt, Is.EqualTo(TargetNow));
        });
    }

    [Test, Category("AC8"), Category("TP-026")]
    public async Task Should_RefuseAsFrozen_When_TheStackOrTheReleaseOfACutIssueIsChanged()
    {
        var yard = World.Yard;
        var cards = await Frozen.SeedAsync(yard);
        await ManagerCuts.CutAsShownAsync(yard.Backend.OpenRelease, Cancellation);
        var bugBefore = await StackRows.PlacementAsync(World.Company, cards.Bug, Cancellation);
        var taskBefore = await StackRows.PlacementAsync(World.Company, cards.Task, Cancellation);
        var issues = Api.Issues(World.Manager.Token);
        var stack = new CaseBody().With("stackId", yard.Frontend.Id);
        var none = new CaseBody().With("release", "NONE");
        var target = new CaseBody().With("release", "TARGET");

        var bugStack = await issues.UpdateRawAsync(cards.Bug, stack, Cancellation);
        var bugNone = await issues.UpdateRawAsync(cards.Bug, none, Cancellation);
        var bugTarget = await issues.UpdateRawAsync(cards.Bug, target, Cancellation);
        var taskStack = await issues.UpdateRawAsync(cards.Task, stack, Cancellation);
        var taskNone = await issues.UpdateRawAsync(cards.Task, none, Cancellation);
        var taskTarget = await issues.UpdateRawAsync(cards.Task, target, Cancellation);

        var bugAfter = await StackRows.PlacementAsync(World.Company, cards.Bug, Cancellation);
        var taskAfter = await StackRows.PlacementAsync(World.Company, cards.Task, Cancellation);
        var cut = await ManagerCuts.ContentsAsync(yard.Backend.OpenRelease, Cancellation);
        Assert.Multiple(() =>
        {
            AreaRefusal.AssertProblem(bugStack, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AreaRefusal.AssertProblem(bugNone, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AreaRefusal.AssertProblem(bugTarget, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AreaRefusal.AssertProblem(taskStack, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AreaRefusal.AssertProblem(taskNone, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AreaRefusal.AssertProblem(taskTarget, HttpStatusCode.UnprocessableEntity, "release-frozen");
            Assert.That(bugAfter, Is.EqualTo(bugBefore), "the bug's placement");
            Assert.That(taskAfter, Is.EqualTo(taskBefore), "the task's placement");
            Assert.That(cut.Issues.Select(issue => issue.Key), Is.EquivalentTo(new[] { cards.Bug, cards.Story }));
        });
    }

    [Test, Category("AC8"), Category("TP-027")]
    public async Task Should_KeepTheIssueOnThePage_When_ADeleteOfACutIssueIsRefused()
    {
        var yard = World.Yard;
        var cards = await Frozen.SeedAsync(yard);
        await ManagerCuts.CutAsShownAsync(yard.Backend.OpenRelease, Cancellation);
        var issues = Api.Issues(World.Manager.Token);

        var bug = await issues.DeleteRawAsync(cards.Bug, Cancellation);
        var task = await issues.DeleteRawAsync(cards.Task, Cancellation);

        var cut = await ManagerCuts.ContentsAsync(yard.Backend.OpenRelease, Cancellation);
        var bugAfter = await StackRows.PlacementAsync(World.Company, cards.Bug, Cancellation);
        var taskAfter = await StackRows.PlacementAsync(World.Company, cards.Task, Cancellation);
        Assert.Multiple(() =>
        {
            AreaRefusal.AssertProblem(bug, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AreaRefusal.AssertProblem(task, HttpStatusCode.UnprocessableEntity, "release-frozen");
            Assert.That(bugAfter.DeletedAt, Is.Null, "the bug");
            Assert.That(taskAfter.DeletedAt, Is.Null, "the task");
            Assert.That(cut.Issues.Select(issue => issue.Key), Is.EquivalentTo(new[] { cards.Bug, cards.Story }));
            Assert.That(
                cut.Issues.Where(issue => issue.Key == cards.Story).SelectMany(issue => issue.Tasks).Select(row => row.Key),
                Is.EqualTo(new[] { cards.Task }),
                "the story's tasks");
        });
    }

    [Test, Category("AC8"), Category("TP-028")]
    public async Task Should_PutTheMergeInTheNewRelease_When_ItArrivesWhileTheCutRuns()
    {
        var yard = World.Yard;
        var hook = await Flow.ConnectAsync(yard, "acme/yard-api");
        var shipped = await Stage.CardAsync(yard, IssueStatusRole.DONE, "Card form", yard.Backend, Placement.Included);
        var held = await Stage.CardAsync(yard, IssueStatusRole.WORKING, "Card saved for later", yard.Backend, Placement.Targeting);
        var merging = await Stage.CardAsync(
            yard, IssueStatusRole.WORKING, "Card logo", yard.Backend, Placement.Tagged, World.Member.Id);
        await Flow.DeliverAsync(hook, hook.Opened(2801, $"{merging} logo", 1));
        var preview = await ManagerCuts.PreviewAsync(yard.Backend.OpenRelease, Cancellation);
        var seen = preview.Contents.Issues.Select(issue => issue.Key).ToArray();
        await using var writer = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString,
            World.Company,
            await Stage.IssueIdAsync(held),
            "SELECT id FROM issue WHERE id = @run FOR UPDATE",
            Cancellation);

        var cutting = ManagerCuts.CutRawAsync(yard.Backend.OpenRelease, AreaBodies.Cut(seen), Cancellation);
        await writer.AwaitWaitersAsync(1, cutting, Cancellation);
        await Flow.QueueAsync(hook, hook.Merged(2801, $"{merging} logo", 2));
        var merge = Flow.DrainAsync(hook);
        await writer.AwaitWaitersAsync(2, merge, Cancellation);
        await writer.CommitAsync(Cancellation);
        var response = await cutting;
        await merge;

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var result = ApiClient.Deserialize<CutResult>(response);
        var cut = await ManagerCuts.ContentsAsync(yard.Backend.OpenRelease, Cancellation);
        var marks = await Flow.MarksAsync(merging);
        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EqualTo(new[] { shipped }), "what the preview showed");
            Assert.That(cut.Issues.Select(issue => issue.Key), Is.EqualTo(seen), "the cut release's list");
            Assert.That(marks.StatusName, Is.EqualTo("Done"), "the merged card's status");
            Assert.That(marks.ReleaseId, Is.EqualTo(result.Next.Id), "the merged card's release");
            Assert.That(marks.IncludedAt, Is.EqualTo(TargetNow), "the merged card is in the new release");
        });
    }
}
