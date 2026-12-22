using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>
/// What a cut does about the needs of the issues it sends to testers (spec <c>docs/specs/2026-12-20-issues-that-ship-together-design.md</c>,
/// AC7, AC8, AC11, AC12 and AC14). A need is unmet when the needing issue goes, the needed one does not and it is not yet cut.
/// </summary>
public sealed class CutNeedsTests : JointTest
{
    [Test, Category("AC7"), Category("TP-025")]
    public async Task Should_Answer409NamingBothIssues_When_TheNeededOneWaitsInAnotherStacksOpenRelease()
    {
        var web = await TaskInAsync(Frontend, "Web: refund button");
        var api = await TaskInAsync(Backend, "API: refunds");
        await NeedAsync(web, api);
        var preview = await ManagerCuts.PreviewAsync(Frontend.Release, Cancellation);

        var refused = await ManagerCuts.CutRawAsync(
            Frontend.Release, JointBodies.Cut(Keys(preview.Contents)), Cancellation);

        var lines = await ReleaseLinesAsync();
        var placement = await PlacementAsync(web);
        Assert.Multiple(() =>
        {
            Assert.That(Pairs(preview), Is.EqualTo(new[] { (web, api) }));
            Assert.That(preview.Needs.Select(need => (need.Needs.Stage, need.Needs.Version)), Is.EqualTo(new[] { (NeedStage.OPEN, "2.5.0") }));
            AssertRefusal(refused, HttpStatusCode.Conflict, "release-needs-unmet", web, api);
            Assert.That(lines, Is.EqualTo(NothingCut));
            Assert.That(placement.ReleaseId, Is.EqualTo(Frontend.Release));
        });
    }

    [Test, Category("AC7"), Category("TP-026")]
    public async Task Should_Answer409_When_TheNeededIssueOrItsStoryIsHeldBack()
    {
        var webList = await TaskInAsync(Frontend, "Web: history list");
        var webButton = await TaskInAsync(Frontend, "Web: refund button");
        var api = await TaskInAsync(Backend, "API: refunds");
        var story = await FileAsync("Story", "API: order history");
        var taskOfStory = await FileAsync("Sub-task", "API: order history query", parentKey: story);
        await InAsync(story, Backend);
        await InAsync(taskOfStory, Backend);
        await TaskInAsync(Backend, "API: icons");
        await NeedAsync(webList, api);
        await NeedAsync(webButton, taskOfStory);
        var seenFrontend = await SeenAsync(Frontend);
        var seenBackend = await SeenAsync(Backend);

        var refused = await ManagerCuts.CutRawAsync(
            Frontend.Release,
            JointBodies.Cut(seenFrontend).With("also", new[] { JointBodies.Also(Backend.Release, seenBackend, [api, story]) }),
            Cancellation);

        var lines = await ReleaseLinesAsync();
        Assert.Multiple(() =>
        {
            AssertRefusal(refused, HttpStatusCode.Conflict, "release-needs-unmet", webList, api, webButton, taskOfStory);
            Assert.That(lines, Is.EqualTo(NothingCut));
        });
    }

    [Test, Category("AC7"), Category("TP-027")]
    public async Task Should_Answer409_When_TheNeededIssueIsInNoRelease()
    {
        var webList = await TaskInAsync(Frontend, "Web: history list");
        var webButton = await TaskInAsync(Frontend, "Web: refund button");
        var webExport = await TaskInAsync(Frontend, "Web: export button");
        var targeting = await FileAsync("Task", "API: history");
        await TargetingAsync(targeting, Backend);
        var waiting = await MergedAndWaitingAsync("API: refunds");
        var done = await UnreleasedAsync("API: export");
        await DoneAsync(done);
        await NeedAsync(webList, targeting);
        await NeedAsync(webButton, waiting);
        await NeedAsync(webExport, done);
        var preview = await ManagerCuts.PreviewAsync(Frontend.Release, Cancellation);

        var refused = await ManagerCuts.CutRawAsync(
            Frontend.Release, JointBodies.Cut(Keys(preview.Contents)), Cancellation);

        var lines = await ReleaseLinesAsync();
        Assert.Multiple(() =>
        {
            Assert.That(Pairs(preview), Is.EquivalentTo(new[] { (webList, targeting), (webButton, waiting), (webExport, done) }));
            Assert.That(preview.Needs.Select(need => need.Needs.Stage), Is.All.EqualTo(NeedStage.NOT_IN_RELEASE));
            AssertRefusal(
                refused, HttpStatusCode.Conflict, "release-needs-unmet", webList, targeting, webButton, waiting, webExport, done);
            Assert.That(lines, Is.EqualTo(NothingCut));
        });
    }

    [Test, Category("AC8"), Category("TP-028")]
    public async Task Should_CutOnly_When_EveryUnmetPairIsAcknowledged()
    {
        var webButton = await TaskInAsync(Frontend, "Web: refund button");
        var webList = await TaskInAsync(Frontend, "Web: history list");
        var webExport = await TaskInAsync(Frontend, "Web: export button");
        var api = await TaskInAsync(Backend, "API: refunds");
        var notNeeded = await TaskInAsync(Backend, "API: order history");
        var unreleased = await UnreleasedAsync("API: export");
        await NeedAsync(webButton, api);
        await NeedAsync(webList, unreleased);
        var seen = await SeenAsync(Frontend);

        var refused = await ManagerCuts.CutRawAsync(
            Frontend.Release,
            JointBodies.Cut(seen, JointBodies.Pair(webButton, api), JointBodies.Pair(unreleased, webList)),
            Cancellation);
        var linesAfterRefusal = await ReleaseLinesAsync();
        var cut = await ManagerCuts.CutAsync(
            Frontend.Release,
            JointBodies.Cut(
                seen,
                JointBodies.Pair(webButton, api),
                JointBodies.Pair(webList, unreleased),
                JointBodies.Pair(webExport, notNeeded)),
            Cancellation);

        var lines = await ReleaseLinesAsync();
        Assert.Multiple(() =>
        {
            AssertRefusal(refused, HttpStatusCode.Conflict, "release-needs-unmet", webList, unreleased);
            Assert.That(linesAfterRefusal, Is.EqualTo(NothingCut));
            Assert.That(Keys(cut.Contents), Is.EquivalentTo(new[] { webButton, webList, webExport }));
            Assert.That(cut.Also, Is.Empty);
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.5.0 OPEN", "Frontend 3.1.0 CUT", "Frontend 3.2.0 OPEN", "Main 1.0.0 OPEN", "Mobile 1.4.0 OPEN",
                }));
        });
    }

    [Test, Category("AC8"), Category("TP-029")]
    public async Task Should_CutNothing_When_ANeedWasAddedAfterThePreview()
    {
        var webButton = await TaskInAsync(Frontend, "Web: refund button");
        var webExport = await TaskInAsync(Frontend, "Web: export button");
        var refunds = await TaskInAsync(Backend, "API: refunds");
        var history = await TaskInAsync(Backend, "API: order history");
        await NeedAsync(webButton, refunds);
        var seen = await SeenAsync(Frontend);
        await NeedAsync(webExport, history);

        var refused = await ManagerCuts.CutRawAsync(
            Frontend.Release, JointBodies.Cut(seen, JointBodies.Pair(webButton, refunds)), Cancellation);

        var lines = await ReleaseLinesAsync();
        var records = await CutRecordsAsync();
        Assert.Multiple(() =>
        {
            AssertRefusal(refused, HttpStatusCode.Conflict, "release-needs-unmet", webExport, history);
            Assert.That(lines, Is.EqualTo(NothingCut));
            Assert.That(records, Is.Empty);
        });
    }

    [Test, Category("AC11"), Category("TP-030")]
    public async Task Should_ListTheNeedAndCutWithNoAcknowledgment_When_OnlyTheNeededStackIsCut()
    {
        var web = await TaskInAsync(Frontend, "Web: refund button");
        var api = await TaskInAsync(Backend, "API: refunds");
        await NeedAsync(web, api);
        var preview = await ManagerCuts.PreviewAsync(Backend.Release, Cancellation);

        var cut = await ManagerCuts.CutAsync(Backend.Release, JointBodies.Cut(Keys(preview.Contents)), Cancellation);

        var lines = await ReleaseLinesAsync();
        var without = await CutWithoutAsync(Backend);
        Assert.Multiple(() =>
        {
            Assert.That(
                preview.Needs.Select(need => (need.Issue.Key, need.Issue.Stage, need.Issue.Version, need.Needs.Key, need.Needs.Version)),
                Is.EqualTo(new[] { (web, NeedStage.OPEN, "3.1.0", api, "2.5.0") }));
            Assert.That(Keys(cut.Contents), Is.EqualTo(new[] { api }));
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.5.0 CUT", "Backend 2.6.0 OPEN", "Frontend 3.1.0 OPEN", "Main 1.0.0 OPEN", "Mobile 1.4.0 OPEN",
                }));
            Assert.That(without, Is.Empty);
        });
    }

    [Test, Category("AC12"), Category("TP-031")]
    public async Task Should_OfferTheAddInThePreview_When_TheNeededWorkIsDoneOrMergedButInNoRelease()
    {
        var webExport = await TaskInAsync(Frontend, "Web: export button");
        var webButton = await TaskInAsync(Frontend, "Web: refund button");
        var done = await UnreleasedAsync("API: currency");
        await DoneAsync(done);
        var merged = await MergedAndWaitingAsync("API: refunds");
        await NeedAsync(webExport, done);
        await NeedAsync(webButton, merged);
        var before = await ManagerCuts.PreviewAsync(Frontend.Release, Cancellation);
        var issues = Api.Issues(World.Manager.Token);

        await issues.IncludeAsync(done, Cancellation);
        await issues.IncludeAsync(merged, Cancellation);
        var after = await ManagerCuts.PreviewAsync(Frontend.Release, Cancellation);
        var seenBackend = await SeenAsync(Backend);
        var cut = await ManagerCuts.CutAsync(
            Frontend.Release,
            JointBodies.Cut(Keys(after.Contents)).With("also", new[] { JointBodies.Also(Backend.Release, seenBackend) }),
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                before.Needs.Select(need => (need.Needs.Key, need.Needs.Stage, need.Needs.Stack?.Name, need.Needs.MergeWaiting)),
                Is.EquivalentTo(new (string, NeedStage, string?, MergeWaitingReason?)[]
                {
                    (done, NeedStage.NOT_IN_RELEASE, "Backend", null),
                    (merged, NeedStage.NOT_IN_RELEASE, "Backend", MergeWaitingReason.NEEDS_SECOND_PERSON),
                }));
            Assert.That(before.Needs.Single(need => need.Needs.Key == done).Needs.Status.Name, Is.EqualTo("Done"));
            Assert.That(
                after.Needs.Select(need => (need.Needs.Key, need.Needs.Stage, need.Needs.Version)),
                Is.EquivalentTo(new[] { (done, NeedStage.OPEN, (string?)"2.5.0"), (merged, NeedStage.OPEN, "2.5.0") }));
            Assert.That(cut.Also.SelectMany(added => Keys(added.Contents)), Is.EquivalentTo(new[] { done, merged }));
        });
    }

    [Test, Category("AC14"), Category("TP-032")]
    public async Task Should_NameInTheAuditRecordOnlyTheNeedsTheCutWentWithout()
    {
        var webButton = await TaskInAsync(Frontend, "Web: refund button");
        var webList = await TaskInAsync(Frontend, "Web: history list");
        var webExport = await TaskInAsync(Frontend, "Web: export button");
        var api = await TaskInAsync(Backend, "API: refunds");
        var notNeeded = await TaskInAsync(Backend, "API: order history");
        var unreleased = await UnreleasedAsync("API: export");
        await NeedAsync(webButton, api);
        await NeedAsync(webList, unreleased);
        var seen = await SeenAsync(Frontend);

        await ManagerCuts.CutAsync(
            Frontend.Release,
            JointBodies.Cut(
                seen,
                JointBodies.Pair(webButton, api),
                JointBodies.Pair(webList, unreleased),
                JointBodies.Pair(webExport, notNeeded)),
            Cancellation);

        var records = await CutRecordsAsync();
        var without = await CutWithoutAsync(Frontend);
        Assert.Multiple(() =>
        {
            Assert.That(records.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Manager.Id }));
            Assert.That(without, Is.EquivalentTo(new[] { webButton, api, webList, unreleased }));
        });
    }
}
