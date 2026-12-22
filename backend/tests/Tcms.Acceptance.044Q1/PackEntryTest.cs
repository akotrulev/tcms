using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Needs;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The base of Q1's tests (plan 044): plan 043's <see cref="VerdictTest"/>, so stack <c>Backend</c> with its open release <c>2.4.0</c> and a
/// release cut through <c>cutRelease</c>. A person writes with a session (<c>Manager</c>, <c>Member</c>), a machine with an assistant's token.
/// </summary>
public abstract class PackEntryTest : VerdictTest
{
    protected PackEntryClient ManagerPacks => PackEntryAs(World.Manager);

    protected PackEntryClient MemberPacks => PackEntryAs(World.Member);

    /// <summary>The assistant the Member connected: an API token, so what it writes is not held.</summary>
    protected PackEntryClient AssistantPacks => PackEntryAs(World.MemberAssistant);

    protected PackEntryClient PackEntryAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new PackEntryClient(Api, actor.Token);
    }

    /// <summary>Done tasks of <c>Payments</c> with these titles, which the Manager then cuts; their keys, in the release page's order.</summary>
    protected async Task<IReadOnlyList<string>> PackEntryCutAsync(params string[] titles)
    {
        var keys = new List<string>();
        foreach (var title in titles)
        {
            keys.Add(await VerdictDoneAsync(title, Payments));
        }

        await CutAsync(Release);
        return keys;
    }

    /// <summary>TD2's W-5, cut with the need of the receipt on the button acknowledged.</summary>
    protected async Task<PackEntryMaterialShop> PackEntryMaterialShopAsync()
    {
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var epic = await PackEntryFileAsync(
            (await PackEntryBodyAsync("Epic", "Refunds and receipts"))
                .With("acceptanceCriteria", new[] { "Every money movement is logged." }));
        var story = await PackEntryFileAsync(
            (await PackEntryBodyAsync("Story", "Refund a card payment"))
                .With("parentKey", epic)
                .With("areaId", Payments)
                .With("summary", "Support can refund a card payment.")
                .With("description", "Support refunds a card payment from the payment page.")
                .With(
                    "acceptanceCriteria",
                    new[]
                    {
                        "A refund above 500.00 EUR needs a second approver.",
                        "A refund is refused 31 days after payment.",
                    }));
        var task = await PackEntryFileAsync(
            (await PackEntryBodyAsync("Sub-task", "Refund endpoint"))
                .With("parentKey", story)
                .With("description", "POST /refunds with the payment id and amount."));
        var receipt = await PackEntryFileAsync(
            (await PackEntryBodyAsync("Task", "Email the receipt")).With("parentKey", epic).With("areaId", Payments));
        var button = await FileAsync("Task", "Receipt download button");
        foreach (var key in new[] { story, task, receipt })
        {
            await InAsync(key, Backend);
            await DoneAsync(key);
        }

        await TargetingAsync(button, frontend);
        await Api.Issues(World.Member.Token).CommentAsync(story, "Refunds go back to the original card only.", Cancellation);
        var page = await PackEntryLinkedPageAsync(story, "Refund policy", "Partial refunds are allowed.");
        await SqlAsync(
            """
            INSERT INTO doc_link (id, company_id, source_type, source_id, target_kind, external_url, relationship)
            VALUES (@id, @company, 'ISSUE', @source, 'EXTERNAL_URL', @url, 'REFERENCES')
            """,
            ("id", Ids.NewId()),
            ("company", World.Company),
            ("source", await VerdictIssueIdAsync(story)),
            ("url", "https://example.test/psp-rules"));
        await PackEntryMirrorLinksAsync();
        var screen = await VerdictDraftAsync(World.Member, "refund-screen.png", "image/png");
        await Api.IssueFiles(World.Member.Token).AttachAsync(story, [screen], Cancellation);
        await new NeedClient(Api, World.Member.Token).AddAsync(receipt, button, Cancellation);
        var preview = await ManagerCuts.PreviewAsync(Release, Cancellation);
        await ManagerCuts.CutAsync(Release, JointBodies.Cut(Keys(preview.Contents), JointBodies.Pair(receipt, button)), Cancellation);
        return new PackEntryMaterialShop(epic, story, task, receipt, button, page);
    }

    /// <summary>Thirteen counted issues in one part of <c>Payments</c>, each with an entry the assistant wrote.</summary>
    protected async Task<PackEntryChangeShop> PackEntryChangeShopAsync()
    {
        await PackEntrySplitAsync(20);
        var retitled = await VerdictDoneAsync("Refund a card payment", Payments);
        var redescribed = await VerdictDoneAsync("Email the receipt", Payments);
        var criterionEdited = await PackEntryDoneWithCriterionAsync("Refuse a late refund");
        var criterionAdded = await PackEntryDoneWithCriterionAsync("Refuse a second refund");
        var taskRetitledStory = await PackEntryStoryAsync("Staff refund list");
        var taskRetitled = await PackEntryTaskAsync(taskRetitledStory, "Refund endpoint");
        var taskRedescribedStory = await PackEntryStoryAsync("Export payments as CSV");
        var taskRedescribed = await PackEntryTaskAsync(taskRedescribedStory, "Export endpoint");
        var linked = await VerdictDoneAsync("Partial refunds", Payments);
        var failed = await VerdictDoneAsync("Receipt total", Payments);
        var commented = await VerdictDoneAsync("Refund history", Payments);
        var commentEdited = await VerdictDoneAsync("Refund reasons", Payments);
        var untouched = await VerdictDoneAsync("Cache the build in CI", Payments);
        var passed = await VerdictDoneAsync("Refund search", Payments);
        var restored = await VerdictDoneAsync("Refund filters", Payments);
        var comment = await Api.Issues(World.Member.Token).CommentAsync(commentEdited, "Reasons are optional.", Cancellation);
        var page = await PackEntryLinkedPageAsync(linked, "Refund policy", "Partial refunds are allowed.");
        await PackEntryMirrorLinksAsync();
        await CutAsync(Release);
        foreach (var key in new[]
        {
            retitled, redescribed, criterionEdited, criterionAdded, taskRetitledStory, taskRedescribedStory, linked, failed, commented,
            commentEdited, untouched, passed, restored,
        })
        {
            await AssistantPacks.SaveAsync(Release, key, PackEntryBodies.Entry("draft one"), Cancellation);
        }

        return new PackEntryChangeShop(
            retitled, redescribed, criterionEdited, criterionAdded, taskRetitledStory, taskRetitled, taskRedescribedStory,
            taskRedescribed, linked, failed, commented, commentEdited, comment.Id, untouched, passed, restored, page);
    }

    /// <summary>Rebuilds the tracker's mirror of the issues' links, which the shared host's frozen clock never does by itself.</summary>
    protected Task PackEntryMirrorLinksAsync() => new TrackerProjections(Suite.App).RefreshDocLinksAsync(World.Company, Cancellation);

    /// <summary>A release area holds at most <paramref name="limit"/> issues from the next cut on.</summary>
    protected async Task PackEntrySplitAsync(int limit)
    {
        var response = await Api.Projects(World.Manager.Token)
            .SaveSettingsRawAsync(World.Project, CutBodies.SettingsWithLimit(limit), Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    /// <summary>The issue as the Member's pack of that part reads it.</summary>
    protected async Task<PackIssue> PackEntryReadAsync(string key, Guid? area, int part = 1) =>
        (await MemberPacks.PackAsync(Release, area, part, Cancellation)).Issues.Single(issue => issue.Key == key);

    /// <summary>A redraft asked for, staged by SQL: <c>requestPackWrite</c> is not this task's to call (test plan 044 §8).</summary>
    protected async Task PackEntryAskRedraftAsync(string key) =>
        await SqlAsync(
            "UPDATE release_pack_entry SET redraft_requested_at = @at WHERE issue_id = @issue",
            ("at", TargetNow),
            ("issue", await VerdictIssueIdAsync(key)));

    /// <summary>A minute passes for every entry written so far: the harness clock stands still (test plan 044 §8).</summary>
    protected Task PackEntryLetTimePassAsync() =>
        SqlAsync("UPDATE release_pack_entry SET written_at = written_at - interval '1 minute'");

    private async Task<CaseBody> PackEntryBodyAsync(string typeName, string title)
    {
        var type = await Api.Issues(World.Manager.Token).TypeIdAsync(World.Project, typeName, Cancellation);
        return IssueBodies.New(World.Project, type, title);
    }

    private async Task<string> PackEntryFileAsync(CaseBody body) =>
        (await Api.Issues(World.Manager.Token).CreateAsync(body, Cancellation)).Key;

    private async Task<string> PackEntryDoneWithCriterionAsync(string title)
    {
        var key = await PackEntryFileAsync(
            (await PackEntryBodyAsync("Task", title))
                .With("areaId", Payments)
                .With("acceptanceCriteria", new[] { "A refund is refused 31 days after payment." }));
        await InAsync(key, Backend);
        await DoneAsync(key);
        return key;
    }

    private async Task<string> PackEntryStoryAsync(string title)
    {
        var key = await FileAsync("Story", title, Payments);
        await InAsync(key, Backend);
        await DoneAsync(key);
        return key;
    }

    private async Task<string> PackEntryTaskAsync(string story, string title)
    {
        var key = await FileAsync("Sub-task", title, parentKey: story);
        await InAsync(key, Backend);
        await DoneAsync(key);
        return key;
    }

    private async Task<DocPage> PackEntryLinkedPageAsync(string key, string title, string statement)
    {
        var pages = Api.DocPages(World.Manager.Token);
        var page = await pages.CreateAsync(World.Project, title, [statement], Cancellation);
        var linked = await pages.LinkRawAsync(
            World.Project,
            page.Id,
            page.Blocks[0].Id,
            new CaseBody().With("sourceType", "ISSUE").With("sourceId", await VerdictIssueIdAsync(key)),
            Cancellation);
        Assert.That(linked.StatusCode, Is.EqualTo(HttpStatusCode.Created), linked.Content);
        return page;
    }
}
