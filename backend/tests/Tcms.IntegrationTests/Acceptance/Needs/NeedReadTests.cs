using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>Plan 042 AC5, AC6 and AC13: the card, the behind mark and the cut or closed release's page.</summary>
[TestFixture]
public sealed class NeedReadTests : NeedTest
{
    /// <summary>TP-021 · AC5 · TC-NEED-037, TC-NEED-035.</summary>
    [Test]
    public async Task Should_NameWhatEachCardNeedsAndWhatNeedsIt_When_TheBoardIsRead()
    {
        var shop = await ShopAsync();
        foreach (var (needing, needed) in new[] { (5, 7), (8, 6), (8, 2), (5, 2) })
        {
            await NeedAsync(shop[needing], shop[needed]);
        }

        var refund = await CardAsync(shop[5]);
        var export = await CardAsync(shop[8]);
        var api = await CardAsync(shop[2]);
        var missing = await CardAsync(shop[7]);
        var app = await CardAsync(shop[6]);
        var unlinked = await CardAsync(shop[1]);

        Assert.Multiple(() =>
        {
            Assert.That(MarksOf(refund.Needs), Is.EqualTo(new[] { (shop[2], false), (shop[7], true) }));
            Assert.That(refund.NeededBy, Is.Empty);
            Assert.That(MarksOf(export.Needs), Is.EqualTo(new[] { (shop[2], false), (shop[6], false) }));
            Assert.That(export.NeededBy, Is.Empty);
            Assert.That(api.Needs, Is.Empty);
            Assert.That(MarksOf(api.NeededBy), Is.EqualTo(new[] { (shop[5], false), (shop[8], false) }));
            Assert.That(MarksOf(missing.NeededBy), Is.EqualTo(new[] { (shop[5], true) }));
            Assert.That(MarksOf(app.NeededBy), Is.EqualTo(new[] { (shop[8], false) }));
            Assert.That(unlinked.Needs, Is.Empty);
            Assert.That(unlinked.NeededBy, Is.Empty);
        });
    }

    /// <summary>
    /// TP-022 · AC6 · TC-NEED-011, TC-NEED-012, W-1. The seven behind pairs of the sixteen, and every other way of being in no
    /// release: only targeting, merged and waiting, done.
    /// </summary>
    [Test]
    public async Task Should_MarkTheNeedBehindOnBothEndsAndTheCard_When_TheNeededIssueHasNotGotAsFar()
    {
        var stages = await StagesAsync();
        var needed = stages.Needed;
        var needing = stages.Needing;
        await NeedEveryPairAsync(stages);
        var targeting = await FileAsync("Task", "Only targeting");
        await Flow.PlaceAsync(targeting, stages.Backend.Stack, stages.Backend.Release, null);
        var waiting = await FileAsync("Task", "Merged and waiting");
        await StackOnlyAsync(waiting, stages.Backend.Stack);
        await SqlAsync("UPDATE issue SET merge_waiting = 'NEEDS_SECOND_PERSON' WHERE issue_key = @key", ("key", waiting));
        var done = await FileAsync("Task", "Done, in no release");
        await StackOnlyAsync(done, stages.Backend.Stack);
        await StatusAsync(done, "Done");
        string[] outside = [targeting, waiting, done];
        foreach (var key in outside)
        {
            await NeedAsync(needing[0], key);
            await NeedAsync(needing[1], key);
        }

        // By needing stage: not in a release, open, cut, closed.
        string[][] behind =
        [
            [needed[0], targeting, waiting, done],
            [needed[0], targeting, waiting, done],
            [needed[0], needed[1]],
            [needed[0], needed[1], needed[2]],
        ];
        for (var stage = 0; stage < needing.Count; stage++)
        {
            var issue = await ReadAsync(needing[stage]);
            var card = await CardAsync(needing[stage]);
            Assert.That(
                issue.Needs.Where(link => link.Behind).Select(link => link.Key), Is.EqualTo(behind[stage]), $"needing stage {stage}");
            Assert.That(
                card.Needs.Where(need => need.Behind).Select(need => need.Key), Is.EqualTo(behind[stage]), $"card, stage {stage}");
        }

        var notMerged = await ReadAsync(needed[0]);
        var open = await ReadAsync(needed[1]);
        var cut = await ReadAsync(needed[2]);
        var closed = await ReadAsync(needed[3]);
        var notMergedCard = await CardAsync(needed[0]);
        var fromOpen = await ReadAsync(needing[1]);
        Assert.Multiple(() =>
        {
            Assert.That(MarksOf(notMerged.NeededBy), Is.EqualTo(needing.Select(key => (key, true))));
            Assert.That(MarksOf(notMergedCard.NeededBy), Is.EqualTo(needing.Select(key => (key, true))));
            Assert.That(
                open.NeededBy.Where(link => link.Behind).Select(link => link.Key), Is.EqualTo(new[] { needing[2], needing[3] }));
            Assert.That(cut.NeededBy.Where(link => link.Behind).Select(link => link.Key), Is.EqualTo(new[] { needing[3] }));
            Assert.That(closed.NeededBy.Where(link => link.Behind), Is.Empty);
            foreach (var key in outside)
            {
                var link = fromOpen.Needs.Single(candidate => candidate.Key == key);
                Assert.That(link.Stage, Is.EqualTo(NeedStage.NOT_IN_RELEASE), link.Title);
                Assert.That(link.ReleaseId, Is.Null, link.Title);
                Assert.That(link.Version, Is.Null, link.Title);
                Assert.That(
                    link.MergeWaiting,
                    Is.EqualTo(key == waiting ? MergeWaitingReason.NEEDS_SECOND_PERSON : (MergeWaitingReason?)null),
                    link.Title);
            }
        });
    }

    /// <summary>TP-023 · AC6 · TC-NEED-011, W-1. The other nine pairs of the sixteen.</summary>
    [Test]
    public async Task Should_NotMarkTheNeedBehind_When_TheNeededIssueIsAsFarOrFurtherAlong()
    {
        var stages = await StagesAsync();
        var needed = stages.Needed;
        var needing = stages.Needing;
        await NeedEveryPairAsync(stages);

        // By needing stage: not in a release, open, cut, closed.
        string[][] level =
        [
            [needed[1], needed[2], needed[3]],
            [needed[1], needed[2], needed[3]],
            [needed[2], needed[3]],
            [needed[3]],
        ];
        for (var stage = 0; stage < needing.Count; stage++)
        {
            var issue = await ReadAsync(needing[stage]);
            var card = await CardAsync(needing[stage]);
            Assert.That(
                issue.Needs.Where(link => !link.Behind).Select(link => link.Key), Is.EqualTo(level[stage]), $"needing stage {stage}");
            Assert.That(
                card.Needs.Where(need => !need.Behind).Select(need => need.Key), Is.EqualTo(level[stage]), $"card, stage {stage}");
        }

        var open = await ReadAsync(needed[1]);
        var cut = await ReadAsync(needed[2]);
        var closed = await ReadAsync(needed[3]);
        var ofClosed = await ReadAsync(needing[3]);
        Assert.Multiple(() =>
        {
            Assert.That(
                open.NeededBy.Where(link => !link.Behind).Select(link => link.Key), Is.EqualTo(new[] { needing[0], needing[1] }));
            Assert.That(
                cut.NeededBy.Where(link => !link.Behind).Select(link => link.Key),
                Is.EqualTo(new[] { needing[0], needing[1], needing[2] }));
            Assert.That(MarksOf(closed.NeededBy), Is.EqualTo(needing.Select(key => (key, false))));
            Assert.That(
                ofClosed.Needs.Select(link => (link.Stage, link.ReleaseId, link.Version)).ToArray(),
                Is.EqualTo(new[]
                {
                    (NeedStage.NOT_IN_RELEASE, (Guid?)null, (string?)null),
                    (NeedStage.OPEN, stages.Backend.Release, "2.5.0"),
                    (NeedStage.CUT, stages.BackendCut, "2.4.0"),
                    (NeedStage.CLOSED, stages.BackendClosed, "2.3.0"),
                }));
        });
    }

    /// <summary>TP-024 · AC13 · TC-NEED-040, TC-NEED-041, TC-NEED-007. The needs are added after Frontend's release is cut.</summary>
    [Test]
    public async Task Should_ShowEachNeedOnTheReleasePageUntilTheOtherSideCatchesUp_When_TheReleaseIsCutOrClosed()
    {
        var shop = await ShopAsync();
        await CutAsync(shop.Frontend.Release);
        await NeedAsync(shop[5], shop[2]);
        await NeedAsync(shop[4], shop[7]);
        await NeedAsync(shop[4], shop[6]);
        var released = shop.Frontend.Release;

        var first = await ManagerCuts.ContentsAsync(released, Cancellation);
        var nextBackend = (await CutAsync(shop.Backend.Release)).Next.Id;
        var backendCut = await ManagerCuts.ContentsAsync(released, Cancellation);
        await Flow.PlaceAsync(shop[7], shop.Backend.Stack, nextBackend, TargetNow);
        var exportOpen = await ManagerCuts.ContentsAsync(released, Cancellation);
        await CutAsync(shop.Mobile.Release);
        await CutAsync(nextBackend);
        var caughtUp = await ManagerCuts.ContentsAsync(released, Cancellation);
        await CloseAsync(released);
        var closed = await ManagerCuts.ContentsAsync(released, Cancellation);
        await CloseAsync(shop.Backend.Release);
        var closedAndCaughtUp = await ManagerCuts.ContentsAsync(released, Cancellation);

        Assert.Multiple(() =>
        {
            AssertRows(first, shop, refunds: true, app: true, export: true, "after the needs are added");
            AssertRows(backendCut, shop, refunds: false, app: true, export: true, "after Backend 2.5.0 is cut");
            AssertRows(exportOpen, shop, refunds: false, app: true, export: true, "after SHP-7 joins Backend 2.6.0");
            AssertRows(caughtUp, shop, refunds: false, app: false, export: false, "after Mobile and Backend 2.6.0 are cut");

            // A closed release is further along than a cut one, so every need that is only cut is behind again.
            Assert.That(closed.Status, Is.EqualTo(ReleaseStatus.CLOSED));
            AssertRows(closed, shop, refunds: true, app: true, export: true, "after Frontend 3.1.0 is closed");
            AssertRows(closedAndCaughtUp, shop, refunds: false, app: true, export: true, "after Backend 2.5.0 is closed too");

            var refundLink = Row(first, shop[5]).Needs?.Single();
            Assert.That(refundLink?.Stage, Is.EqualTo(NeedStage.OPEN));
            Assert.That(refundLink?.Version, Is.EqualTo("2.5.0"));
            var exportLink = Row(exportOpen, shop[3]).Tasks[0].Needs[1];
            Assert.That(exportLink.Stage, Is.EqualTo(NeedStage.OPEN));
            Assert.That(exportLink.Version, Is.EqualTo("2.6.0"));
        });
    }

    private Task CloseAsync(Guid releaseId) =>
        SqlAsync(
            "UPDATE release SET status = 'CLOSED', closed_at = CAST(@at AS timestamptz) WHERE id = @release",
            ("at", TargetNow.ToUniversalTime()),
            ("release", releaseId));

    private static ReleaseIssue Row(ReleaseContents contents, string key) => contents.Issues.Single(issue => issue.Key == key);

    /// <summary>
    /// Frontend's three rows: SHP-5 needs SHP-2 (behind when <paramref name="refunds"/>), the task SHP-4 under SHP-3 needs SHP-6
    /// (<paramref name="app"/>) and SHP-7 (<paramref name="export"/>), and SHP-3 and SHP-8 need nothing.
    /// </summary>
    private static void AssertRows(ReleaseContents contents, NeedShop shop, bool refunds, bool app, bool export, string when)
    {
        Assert.That(contents.Issues.Select(issue => issue.Key), Is.EquivalentTo(shop.Of(3, 5, 8)), when);
        var story = Row(contents, shop[3]);
        Assert.That(story.Needs, Is.Empty, when);
        Assert.That(Row(contents, shop[8]).Needs, Is.Empty, when);
        Assert.That(MarksOf(Row(contents, shop[5]).Needs), Is.EqualTo(new[] { (shop[2], refunds) }), when);
        Assert.That(story.Tasks.Select(task => task.Key), Is.EqualTo(shop.Of(4)), when);
        Assert.That(MarksOf(story.Tasks[0].Needs), Is.EqualTo(new[] { (shop[6], app), (shop[7], export) }), when);
    }
}
