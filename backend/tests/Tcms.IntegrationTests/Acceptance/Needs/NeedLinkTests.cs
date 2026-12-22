using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>Plan 042 AC1–AC4 and AC16: adding and removing a need, who may, what is refused, and which links stop being shown.</summary>
[TestFixture]
public sealed class NeedLinkTests : NeedTest
{
    /// <summary>TP-009 · AC1 · TC-NEED-001.</summary>
    [Test]
    public async Task Should_ShowTheNeedOnBothIssuesAndRecordIt_When_AMemberAddsIt()
    {
        var shop = await ShopAsync();
        await StatusAsync(shop[2], "Working");

        var added = await NeedAsync(shop[5], shop[2]);

        var needed = await ReadAsync(shop[2]);
        var needingHistory = await NeedHistoryAsync(shop[5]);
        var neededHistory = await NeedHistoryAsync(shop[2]);
        Assert.That(added.Key, Is.EqualTo(shop[5]));
        Assert.That(KeysOf(added.Needs), Is.EqualTo(shop.Of(2)));
        Assert.That(KeysOf(needed.NeededBy), Is.EqualTo(shop.Of(5)));
        var api = added.Needs[0];
        var web = needed.NeededBy[0];
        Assert.Multiple(() =>
        {
            Assert.That(added.NeededBy, Is.Empty);
            Assert.That(needed.Needs, Is.Empty);
            Assert.That(api.Title, Is.EqualTo("API: refunds"));
            Assert.That(api.Stack?.Id, Is.EqualTo(shop.Backend.Stack));
            Assert.That(api.Stack?.Name, Is.EqualTo("Backend"));
            Assert.That(api.Status.Name, Is.EqualTo("Working"));
            Assert.That(api.Stage, Is.EqualTo(NeedStage.OPEN));
            Assert.That(api.ReleaseId, Is.EqualTo(shop.Backend.Release));
            Assert.That(api.Version, Is.EqualTo("2.5.0"));
            Assert.That(api.MergeWaiting, Is.Null);
            Assert.That(api.Behind, Is.False);
            Assert.That(web.Title, Is.EqualTo("Web: refund button"));
            Assert.That(web.Stack?.Name, Is.EqualTo("Frontend"));
            Assert.That(web.Status.Name, Is.EqualTo("To do"));
            Assert.That(web.Stage, Is.EqualTo(NeedStage.OPEN));
            Assert.That(web.ReleaseId, Is.EqualTo(shop.Frontend.Release));
            Assert.That(web.Version, Is.EqualTo("3.1.0"));
            Assert.That(web.Behind, Is.False);
            Assert.That(needingHistory, Is.EqualTo(new[] { ("issue.need_added", (Guid?)World.Member.Id) }));
            Assert.That(neededHistory, Is.EqualTo(new[] { ("issue.need_added", (Guid?)World.Member.Id) }));
        });
    }

    /// <summary>TP-010 · AC1 · TC-NEED-001, TC-NEED-034.</summary>
    [Test]
    public async Task Should_EmptyBothListsAndRecordItOnce_When_ANeedIsRemoved()
    {
        var shop = await ShopAsync();
        await NeedAsync(shop[5], shop[2]);
        var member = NeedsAs(World.Member);

        var removed = await member.RemoveAsync(shop[5], shop[2], Cancellation);

        var needed = await ReadAsync(shop[2]);
        var again = await member.RemoveAsync(shop[5], shop[2], Cancellation);
        var neverThere = await member.RemoveAsync(shop[8], shop[1], Cancellation);
        var needingHistory = await NeedHistoryAsync(shop[5]);
        var neededHistory = await NeedHistoryAsync(shop[2]);
        var untouched = await NeedHistoryAsync(shop[8]);
        var both = new[] { ("issue.need_added", (Guid?)World.Member.Id), ("issue.need_removed", (Guid?)World.Member.Id) };
        Assert.Multiple(() =>
        {
            Assert.That(removed.Needs, Is.Empty);
            Assert.That(needed.NeededBy, Is.Empty);
            Assert.That(again.Needs, Is.Empty);
            Assert.That(neverThere.Needs, Is.Empty);
            Assert.That(needingHistory, Is.EquivalentTo(both));
            Assert.That(neededHistory, Is.EquivalentTo(both));
            Assert.That(untouched, Is.Empty);
        });
    }

    /// <summary>TP-011 · AC2 · TC-NEED-030, TC-NEED-010.</summary>
    [Test]
    public async Task Should_LetACiCredentialAddAndRemoveAndAnAssistantAdd_When_TheyMayEditTheIssue()
    {
        var shop = await ShopAsync();
        var ci = NeedsAs(World.Ci);

        await ci.AddAsync(shop[5], shop[2], Cancellation);
        var added = await ReadAsync(shop[5]);
        await ci.RemoveAsync(shop[5], shop[2], Cancellation);
        var removedFrom = await ReadAsync(shop[5]);
        var other = await ReadAsync(shop[2]);
        await NeedsAs(World.MemberAssistant).AddAsync(shop[4], shop[7], Cancellation);
        var context = await Api.Issues(World.MemberAssistant.Token).AgentContextAsync(shop[4], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(KeysOf(added.Needs), Is.EqualTo(shop.Of(2)));
            Assert.That(removedFrom.Needs, Is.Empty);
            Assert.That(other.NeededBy, Is.Empty);
            Assert.That(KeysOf(context.Needs), Is.EqualTo(shop.Of(7)));
            Assert.That(KeysOf(context.Issue.Needs), Is.EqualTo(shop.Of(7)));
        });
    }

    /// <summary>TP-012 · AC2 · TC-NEED-030. A person who cannot see the project gets <c>404</c>, not <c>403</c> (TD1 OQ1).</summary>
    [Test]
    public async Task Should_AnswerNotFoundAndChangeNothing_When_ThePersonHasNoGrantOnTheProject()
    {
        var shop = await ShopAsync();
        await NeedAsync(shop[8], shop[1]);

        foreach (var actor in new[] { World.NoGrant, World.Outsider })
        {
            var add = await NeedsAs(actor).AddRawAsync(shop[5], shop[2], Cancellation);
            var remove = await NeedsAs(actor).RemoveRawAsync(shop[8], shop[1], Cancellation);
            Assert.That(add.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), add.Content);
            Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), remove.Content);
        }

        var refused = await ReadAsync(shop[5]);
        var kept = await ReadAsync(shop[8]);
        var refusedHistory = await NeedHistoryAsync(shop[5]);
        var keptHistory = await NeedHistoryAsync(shop[8]);
        var allowed = await NeedAsync(shop[5], shop[2]);
        Assert.Multiple(() =>
        {
            Assert.That(refused.Needs, Is.Empty);
            Assert.That(refusedHistory, Is.Empty);
            Assert.That(KeysOf(kept.Needs), Is.EqualTo(shop.Of(1)));
            Assert.That(keptHistory, Is.EqualTo(new[] { ("issue.need_added", (Guid?)World.Member.Id) }));
            Assert.That(KeysOf(allowed.Needs), Is.EqualTo(shop.Of(2)), "The same call is accepted from someone with a grant.");
        });
    }

    /// <summary>TP-013 · AC3 · TC-NEED-032.</summary>
    [Test]
    public async Task Should_RefuseNeedSameIssue_When_AnIssueWouldNeedItself()
    {
        var shop = await ShopAsync();

        foreach (var key in shop.Of(5, 10))
        {
            var response = await NeedsAs(World.Member).AddRawAsync(key, key, Cancellation);
            AssertProblem(response, HttpStatusCode.UnprocessableEntity, "need-same-issue");
        }

        await AssertNothingRecordedAsync(shop.Of(5, 10));
    }

    /// <summary>TP-014 · AC3 · TC-NEED-032.</summary>
    [Test]
    public async Task Should_RefuseNeedSameStack_When_BothIssuesAreOfOneStack()
    {
        var shop = await ShopAsync();

        var frontend = await NeedsAs(World.Member).AddRawAsync(shop[5], shop[8], Cancellation);
        var backend = await NeedsAs(World.Member).AddRawAsync(shop[2], shop[7], Cancellation);

        AssertProblem(frontend, HttpStatusCode.UnprocessableEntity, "need-same-stack");
        AssertProblem(backend, HttpStatusCode.UnprocessableEntity, "need-same-stack");
        await AssertNothingRecordedAsync(shop.Of(5, 8, 2, 7));
    }

    /// <summary>TP-015 · AC3 · TC-NEED-032. SHP-10 has no stack and SHP-9 is an epic, on either end.</summary>
    [Test]
    public async Task Should_RefuseNeedWithoutStackNamingTheIssue_When_EitherEndHasNoStack()
    {
        var shop = await ShopAsync();

        foreach (var (needing, needed, stackless) in new[] { (10, 2, 10), (9, 2, 9), (5, 10, 10), (5, 9, 9) })
        {
            var response = await NeedsAs(World.Member).AddRawAsync(shop[needing], shop[needed], Cancellation);
            AssertProblem(response, HttpStatusCode.UnprocessableEntity, "need-without-stack");
            Assert.That(
                ApiClient.Deserialize<Problem>(response).Detail, Does.Contain(shop[stackless]), $"SHP-{needing} needs SHP-{needed}");
        }

        await AssertNothingRecordedAsync(shop.Of(5, 2, 10, 9));
    }

    /// <summary>TP-016 · AC3 · TC-NEED-033.</summary>
    [Test]
    public async Task Should_AnswerNotFoundAndChangeNothing_When_TheOtherKeyIsNoLiveIssueOfTheProject()
    {
        var shop = await ShopAsync();
        var otherProject = await FileAsync(World.Manager, World.OtherProject, "Task", "Another project's work");
        await StackOnlyAsync(otherProject, World.OtherMain);

        // Umbra's project shares the key prefix, so its issue takes a number Acme's project does not have.
        var otherCompany = string.Empty;
        for (var number = 1; number <= shop.Keys.Count + 1; number++)
        {
            otherCompany = await FileAsync(World.Outsider, World.UmbraProject, "Task", $"Umbra's work {number}");
        }

        await Seed.PlaceIssueRowAsync(World.UmbraCompany, otherCompany, World.UmbraMain, null, null, Cancellation);
        await Seed.SoftDeleteIssueRowAsync(World.Company, shop[11], Cancellation);
        Assert.That(shop.Keys, Does.Not.Contain(otherCompany));
        var member = NeedsAs(World.Member);
        var pairs = new[]
        {
            (shop[5], otherProject), (shop[5], otherCompany), (shop[5], "STK-999"), (shop[5], shop[11]), (otherProject, shop[2]),
        };

        foreach (var (key, needsKey) in pairs)
        {
            var add = await member.AddRawAsync(key, needsKey, Cancellation);
            var remove = await member.RemoveRawAsync(key, needsKey, Cancellation);
            Assert.That(add.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"PUT {key} needs {needsKey}: {add.Content}");
            Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"DELETE {key} needs {needsKey}: {remove.Content}");
        }

        await AssertNothingRecordedAsync(shop.Of(5, 2));
        var elsewhere = await ReadAsync(otherProject);
        var umbra = await Api.Issues(World.Outsider.Token).GetAsync(otherCompany, Cancellation);
        var allowed = await NeedAsync(shop[5], shop[2]);
        Assert.Multiple(() =>
        {
            Assert.That(elsewhere.Needs, Is.Empty);
            Assert.That(elsewhere.NeededBy, Is.Empty);
            Assert.That(umbra.Needs, Is.Empty);
            Assert.That(umbra.NeededBy, Is.Empty);
            Assert.That(KeysOf(allowed.Needs), Is.EqualTo(shop.Of(2)), "A live issue of the project is accepted.");
        });
    }

    /// <summary>TP-017 · AC3 · TC-NEED-034.</summary>
    [Test]
    public async Task Should_KeepOneLinkAndOneHistoryEntry_When_TheSameNeedIsAddedTwice()
    {
        var shop = await ShopAsync();
        await NeedAsync(shop[5], shop[2]);

        var again = await NeedAsync(shop[5], shop[2]);

        var needed = await ReadAsync(shop[2]);
        var needingHistory = await NeedHistoryAsync(shop[5]);
        var neededHistory = await NeedHistoryAsync(shop[2]);
        Assert.Multiple(() =>
        {
            Assert.That(KeysOf(again.Needs), Is.EqualTo(shop.Of(2)));
            Assert.That(KeysOf(needed.NeededBy), Is.EqualTo(shop.Of(5)));
            Assert.That(needingHistory, Is.EqualTo(new[] { ("issue.need_added", (Guid?)World.Member.Id) }));
            Assert.That(neededHistory, Is.EqualTo(new[] { ("issue.need_added", (Guid?)World.Member.Id) }));
        });
    }

    /// <summary>TP-018 · AC4 · TC-NEED-035, W-4: by number, where SHP-11 comes after SHP-2 and SHP-6.</summary>
    [Test]
    public async Task Should_ListByTheOtherIssuesNumber_When_AnIssueNeedsSeveralAndIsNeededBySeveral()
    {
        var shop = await ShopAsync();
        Assert.That(shop.Of(2, 6, 11), Is.EqualTo(new[] { "STK-2", "STK-6", "STK-11" }));
        foreach (var (needing, needed) in new[] { (5, 11), (5, 6), (8, 2), (5, 2), (4, 2) })
        {
            await NeedAsync(shop[needing], shop[needed]);
        }

        var needs = await ReadAsync(shop[5]);
        var neededBy = await ReadAsync(shop[2]);

        Assert.Multiple(() =>
        {
            Assert.That(KeysOf(needs.Needs), Is.EqualTo(shop.Of(2, 6, 11)));
            Assert.That(KeysOf(neededBy.NeededBy), Is.EqualTo(shop.Of(4, 5, 8)));
        });
    }

    /// <summary>TP-019 · AC4 · TC-NEED-019.</summary>
    [Test]
    public async Task Should_ShowEachInBothLists_When_TwoIssuesNeedEachOther()
    {
        var shop = await ShopAsync();

        await NeedAsync(shop[5], shop[2]);
        await NeedAsync(shop[2], shop[5]);

        var web = await ReadAsync(shop[5]);
        var api = await ReadAsync(shop[2]);
        Assert.Multiple(() =>
        {
            Assert.That(KeysOf(web.Needs), Is.EqualTo(shop.Of(2)));
            Assert.That(KeysOf(web.NeededBy), Is.EqualTo(shop.Of(2)));
            Assert.That(KeysOf(api.Needs), Is.EqualTo(shop.Of(5)));
            Assert.That(KeysOf(api.NeededBy), Is.EqualTo(shop.Of(5)));
        });
    }

    /// <summary>
    /// TP-020 · AC16 · TC-NEED-042, TC-NEED-043, TC-NEED-044. SHP-2 (needed) and SHP-1 (needing) are deleted and SHP-7 (needed)
    /// becomes an epic; SHP-6 moves to SHP-8's stack, and that need stays.
    /// </summary>
    [Test]
    public async Task Should_HideTheNeedAndNeverWarn_When_TheOtherEndIsDeletedOrBecameAnEpic()
    {
        var shop = await ShopAsync();
        foreach (var (needing, needed) in new[] { (5, 2), (5, 7), (1, 5), (8, 6) })
        {
            await NeedAsync(shop[needing], shop[needed]);
        }

        await Seed.SoftDeleteIssueRowAsync(World.Company, shop[2], Cancellation);
        await Seed.SoftDeleteIssueRowAsync(World.Company, shop[1], Cancellation);
        await SqlAsync(
            """
            UPDATE issue SET type_id = @type, stack_id = NULL, release_id = NULL, release_included_at = NULL
             WHERE issue_key = @key
            """,
            ("type", await EpicTypeAsync()),
            ("key", shop[7]));
        await InAsync(shop[6], shop.Frontend);

        var web = await ReadAsync(shop[5]);
        var button = await ReadAsync(shop[8]);
        var moved = await ReadAsync(shop[6]);
        var epic = await ReadAsync(shop[7]);
        var webCard = await CardAsync(shop[5]);
        var buttonCard = await CardAsync(shop[8]);
        var preview = await ManagerCuts.PreviewAsync(shop.Frontend.Release, Cancellation);
        var cut = await CutAsync(shop.Frontend.Release);
        var contents = await ManagerCuts.ContentsAsync(shop.Frontend.Release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(web.Needs, Is.Empty);
            Assert.That(web.NeededBy, Is.Empty);
            Assert.That(KeysOf(button.Needs), Is.EqualTo(shop.Of(6)));
            Assert.That(KeysOf(moved.NeededBy), Is.EqualTo(shop.Of(8)));
            Assert.That(epic.Needs, Is.Empty);
            Assert.That(epic.NeededBy, Is.Empty);
            Assert.That(webCard.Needs, Is.Empty);
            Assert.That(webCard.NeededBy, Is.Empty);
            Assert.That(MarksOf(buttonCard.Needs), Is.EqualTo(new[] { (shop[6], false) }));
            Assert.That(
                preview.Needs.Select(pair => (pair.Issue.Key, pair.Needs.Key)).ToArray(),
                Is.EqualTo(new[] { (shop[8], shop[6]) }));
            Assert.That(cut.Contents.Status, Is.EqualTo(ReleaseStatus.CUT));
            AssertOnlyNeeds(preview.Contents, shop[8], shop.Of(6));
            AssertOnlyNeeds(contents, shop[8], shop.Of(6));
        });
    }

    /// <summary>Every row of the release, and every task line under one, needs nothing but <paramref name="key"/>'s <paramref name="needs"/>.</summary>
    private static void AssertOnlyNeeds(ReleaseContents contents, string key, string[] needs)
    {
        Assert.That(contents.Issues.Select(row => row.Key), Does.Contain(key));
        foreach (var row in contents.Issues)
        {
            Assert.That(KeysOf(row.Needs), Is.EqualTo(row.Key == key ? needs : []), row.Key);
            foreach (var task in row.Tasks)
            {
                Assert.That(task.Needs, Is.Empty, task.Key);
            }
        }
    }

    private async Task AssertNothingRecordedAsync(IReadOnlyList<string> keys)
    {
        foreach (var key in keys)
        {
            var issue = await ReadAsync(key);
            Assert.That(issue.Needs, Is.Empty, key);
            Assert.That(issue.NeededBy, Is.Empty, key);
            Assert.That(await NeedHistoryAsync(key), Is.Empty, key);
        }
    }
}
