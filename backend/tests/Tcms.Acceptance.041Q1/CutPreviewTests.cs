using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>What a Manager sees before confirming (spec, AC2, AC4 and AC5).</summary>
public sealed class CutPreviewTests : CutTest
{
    [Test, Category("AC2"), Category("TP-008")]
    public async Task Should_ShowEveryIssueThatWillGo_With_ItsAreaAudienceAndTheNextVersion()
    {
        var shop = await ShopAsync();

        var preview = await ManagerCuts.PreviewAsync(shop.Backend.Release, Cancellation);

        var contents = preview.Contents;
        var lines = await ReleaseLinesAsync();
        Assert.Multiple(() =>
        {
            Assert.That(contents.ReleaseId, Is.EqualTo(shop.Backend.Release));
            Assert.That(contents.StackId, Is.EqualTo(shop.Backend.Stack));
            Assert.That(contents.StackName, Is.EqualTo("Backend"));
            Assert.That(contents.Version, Is.EqualTo("2.4.0"));
            Assert.That(contents.Status, Is.EqualTo(ReleaseStatus.OPEN));
            Assert.That(contents.CutAt, Is.Null);
            Assert.That(contents.CutBy, Is.Null);
            Assert.That(contents.AreaLimit, Is.EqualTo(9));
            Assert.That(Keys(contents), Is.EqualTo(shop.Of(1, 4, 5, 8, 6, 7, 9)));
            Assert.That(
                contents.Issues.Select(issue => (issue.AudienceId, issue.AreaId)),
                Is.EqualTo(new (Guid?, Guid?)[]
                {
                    (Customers, Checkout),
                    (Customers, Checkout),
                    (Customers, Payments),
                    (Customers, null),
                    (Operators, Payments),
                    (null, Checkout),
                    (null, null),
                }));
            Assert.That(contents.Audiences.Select(audience => audience.Id), Is.EqualTo(new[] { Customers, Operators }));
            Assert.That(contents.Areas.Select(area => area.Id), Is.EqualTo(new[] { Checkout, Payments }));
            Assert.That(contents.ReleaseAreas, Is.Empty);
            Assert.That(contents.Issues.Select(issue => issue.Part), Is.All.EqualTo(1));
            Assert.That(Row(contents, shop[1]).Tasks.Select(task => task.Key), Is.EquivalentTo(shop.Of(2, 3)));
            Assert.That(preview.TargetingCount, Is.EqualTo(2));
            Assert.That(preview.NextVersion, Is.EqualTo("2.5.0"));
            Assert.That(lines, Is.EqualTo(new[] { "Backend 2.4.0 OPEN", "Main 1.0.0 OPEN" }));
        });
    }

    [Test, Category("AC4"), Category("TP-009")]
    public async Task Should_NameTheMergedIssuesWaitingForThisStackOrForNone()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.0.0");
        await TaskInAsync(backend, "Card form");
        var secondPerson = await WaitingAsync("Refund screen", backend.Stack, MergeWaitingReason.NEEDS_SECOND_PERSON);
        var noStack = await WaitingAsync("Card logo", null, MergeWaitingReason.NEEDS_STACK);
        var moveRefused = await WaitingAsync("Receipts", backend.Stack, MergeWaitingReason.MOVE_NOT_ALLOWED);
        await WaitingAsync("Card form styles", frontend.Stack, MergeWaitingReason.NEEDS_SECOND_PERSON);
        var deleted = await WaitingAsync("Old refund screen", backend.Stack, MergeWaitingReason.NEEDS_SECOND_PERSON);
        await Seed.SoftDeleteIssueRowAsync(World.Company, deleted, Cancellation);

        var before = await ManagerCuts.PreviewAsync(backend.Release, Cancellation);
        await Api.Issues(World.Manager.Token).IncludeAsync(secondPerson, Cancellation);
        var after = await ManagerCuts.PreviewAsync(backend.Release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                before.Waiting.Select(issue => (issue.Key, issue.Title, issue.Reason, issue.StackId)),
                Is.EquivalentTo(new (string, string, MergeWaitingReason, Guid?)[]
                {
                    (secondPerson, "Refund screen", MergeWaitingReason.NEEDS_SECOND_PERSON, backend.Stack),
                    (noStack, "Card logo", MergeWaitingReason.NEEDS_STACK, null),
                    (moveRefused, "Receipts", MergeWaitingReason.MOVE_NOT_ALLOWED, backend.Stack),
                }));
            Assert.That(Keys(before.Contents), Does.Not.Contain(secondPerson));
            Assert.That(Keys(after.Contents), Does.Contain(secondPerson));
            Assert.That(after.Waiting.Select(issue => issue.Key), Is.EquivalentTo(new[] { noStack, moveRefused }));
        });
    }

    [Test, Category("AC5"), Category("TP-010")]
    public async Task Should_CarryWhatNeedsALook_And_StillCut()
    {
        var shop = await ShopAsync();
        await SqlAsync(
            """
            UPDATE issue SET area_confirmed = true, audience_confirmed = true, stack_confirmed = true, summary_confirmed = true,
                             proposed_area = NULL, sort_requested_at = NULL, sort_attempts = 0
             WHERE project_id = @project
            """,
            ("project", World.Project));
        await SqlAsync("UPDATE issue SET area_confirmed = false WHERE issue_key = @key", ("key", shop[4]));
        await SqlAsync(
            "UPDATE issue SET summary = 'Card limits', summary_confirmed = false WHERE issue_key = @key", ("key", shop[5]));
        await SqlAsync("UPDATE issue SET proposed_area = 'Gift cards' WHERE issue_key = @key", ("key", shop[8]));
        await SqlAsync("UPDATE issue SET sort_requested_at = now() WHERE issue_key = @key", ("key", shop[6]));

        var preview = await ManagerCuts.PreviewAsync(shop.Backend.Release, Cancellation);
        var cut = await ManagerCuts.CutAsync(
            shop.Backend.Release, CutBodies.Of(Keys(preview.Contents), [], null, null), Cancellation);

        var rows = preview.Contents.Issues;
        Assert.Multiple(() =>
        {
            Assert.That(Row(preview.Contents, shop[4]).Suggested, Is.EqualTo(new[] { SortingField.AREA }));
            Assert.That(Row(preview.Contents, shop[5]).Suggested, Is.EqualTo(new[] { SortingField.SUMMARY }));
            Assert.That(rows.Where(row => row.Suggested.Count > 0).Select(row => row.Key), Is.EquivalentTo(shop.Of(4, 5)));
            Assert.That(
                rows.Where(row => row.ProposedArea is not null).Select(row => (row.Key, row.ProposedArea)),
                Is.EqualTo(new[] { (shop[8], (string?)"Gift cards") }));
            Assert.That(rows.Where(row => row.SortingPending).Select(row => row.Key), Is.EqualTo(shop.Of(6)));
            Assert.That(rows.Where(row => row.AreaId is null).Select(row => row.Key), Is.EquivalentTo(shop.Of(8, 9)));
            Assert.That(rows.Where(row => row.AudienceId is null).Select(row => row.Key), Is.EquivalentTo(shop.Of(7, 9)));
            Assert.That(cut.Contents.Status, Is.EqualTo(ReleaseStatus.CUT));
            Assert.That(Keys(cut.Contents), Is.EquivalentTo(shop.Of(1, 4, 5, 6, 7, 8, 9)));
        });
    }

    /// <summary>A Task outside every release with the mark a merged pull request leaves when it could not finish it.</summary>
    private async Task<string> WaitingAsync(string title, Guid? stackId, MergeWaitingReason reason)
    {
        var key = await FileAsync("Task", title);
        await SqlAsync(
            "UPDATE issue SET stack_id = CAST(@stack AS uuid), merge_waiting = @reason WHERE issue_key = @key",
            ("stack", stackId),
            ("reason", reason.ToString()),
            ("key", key));
        return key;
    }
}
