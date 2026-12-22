using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Sorting;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>What a release's page is read from, what a cut records and who reaches neither (spec, AC9, AC14, AC16 and AC17).</summary>
public sealed class ReleaseContentsTests : CutTest
{
    [Test, Category("AC17"), Category("TP-015")]
    public async Task Should_Answer404_When_TheCallerIsOfAnotherCompanyOrHoldsNoGrant()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        await TaskInAsync(backend, "Card form");
        var seen = Keys((await ManagerCuts.PreviewAsync(backend.Release, Cancellation)).Contents);
        var body = CutBodies.Of(seen, [], null, null);

        var whileOpen = await AskAsStrangersAsync(backend.Release, body);
        var linesWhileOpen = await ReleaseLinesAsync();
        await ManagerCuts.CutAsync(backend.Release, body, Cancellation);
        var whenCut = await AskAsStrangersAsync(backend.Release, body);
        var lines = await ReleaseLinesAsync();

        Assert.Multiple(() =>
        {
            Assert.That(whileOpen, Has.Count.EqualTo(6).And.All.EqualTo(HttpStatusCode.NotFound));
            Assert.That(linesWhileOpen, Is.EqualTo(new[] { "Backend 2.4.0 OPEN", "Main 1.0.0 OPEN" }));
            Assert.That(whenCut, Has.Count.EqualTo(6).And.All.EqualTo(HttpStatusCode.NotFound));
            Assert.That(lines, Is.EqualTo(new[] { "Backend 2.4.0 CUT", "Backend 2.5.0 OPEN", "Main 1.0.0 OPEN" }));
        });
    }

    [Test, Category("AC9"), Category("TP-021")]
    public async Task Should_ListWhatIsInTheRelease_ByAudienceAreaAndNumber_With_TasksUnderTheirStory()
    {
        var shop = await ShopAsync();
        await Api.Issues(World.Manager.Token).UpdateAsync(
            shop[2], new CaseBody().With("areaId", Payments).With("audienceId", Operators), Cancellation);

        var open = await ContentsAsync(shop.Backend.Release);
        await CutAsync(shop.Backend.Release);
        var cut = await ContentsAsync(shop.Backend.Release);

        Assert.Multiple(() =>
        {
            Assert.That(open.Status, Is.EqualTo(ReleaseStatus.OPEN));
            Assert.That(Keys(open), Is.EqualTo(shop.Of(1, 4, 5, 8, 6, 7, 9)));
            Assert.That(Row(open, shop[1]).Tasks.Select(task => task.Key), Is.EquivalentTo(shop.Of(2, 3)));
            Assert.That(Row(open, shop[1]).AreaId, Is.EqualTo(Checkout));
            Assert.That(Row(open, shop[1]).AudienceId, Is.EqualTo(Customers));
            Assert.That(Row(open, shop[1]).Summary, Is.EqualTo("Pay with a saved card"));
            Assert.That(Row(open, shop[6]).Summary, Is.EqualTo("Refunds show the card used"));
            Assert.That(Row(open, shop[4]).Summary, Is.Null);
            Assert.That(open.ReleaseAreas, Is.Empty);
            Assert.That(open.Issues.Select(issue => issue.Part), Is.All.EqualTo(1));
            Assert.That(cut.Status, Is.EqualTo(ReleaseStatus.CUT));
            Assert.That(cut.CutBy?.Id, Is.EqualTo(World.Manager.Id));
            Assert.That(Keys(cut), Is.EqualTo(shop.Of(1, 4, 5, 8, 6, 7, 9)));
            Assert.That(Row(cut, shop[1]).Tasks.Select(task => task.Key), Is.EquivalentTo(shop.Of(2, 3)));
            Assert.That(
                cut.ReleaseAreas.Select(area => (area.AreaId, area.Part)),
                Is.EquivalentTo(new (Guid?, int)[] { (Checkout, 1), (Payments, 1), (null, 1) }));
        });
    }

    [Test, Category("AC14"), Category("TP-022")]
    public async Task Should_MoveACorrectedIssue_And_KeepTheList()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var checkout = await TasksInAsync(backend, 10, Checkout, Customers);
        var payment = await TaskInAsync(backend, "Refund screen", Payments, Customers);
        var tenth = checkout[9];
        var all = checkout.Append(payment).ToArray();
        await CutAsync(backend.Release);
        var cut = await ContentsAsync(backend.Release);

        var inPayments = await CorrectAsync(backend.Release, tenth, "areaId", Payments);
        var backInCheckout = await CorrectAsync(backend.Release, tenth, "areaId", Checkout);
        var forOperators = await CorrectAsync(backend.Release, tenth, "audienceId", Operators);
        var paymentsEmpty = await CorrectAsync(backend.Release, payment, "areaId", Search);
        var retired = await Api.Classification(World.Manager.Token).RetireValueRawAsync(World.Project, Checkout, Cancellation);
        var checkoutRetired = await ContentsAsync(backend.Release);

        Assert.Multiple(() =>
        {
            Assert.That(Row(cut, tenth).Part, Is.EqualTo(2));
            Assert.That(Row(inPayments, tenth).AreaId, Is.EqualTo(Payments));
            Assert.That(Row(inPayments, tenth).Part, Is.EqualTo(1));
            Assert.That(Keys(inPayments), Is.EquivalentTo(all));
            Assert.That(Row(backInCheckout, tenth).AreaId, Is.EqualTo(Checkout));
            Assert.That(Row(backInCheckout, tenth).Part, Is.EqualTo(2));
            Assert.That(Row(forOperators, tenth).AudienceId, Is.EqualTo(Operators));
            Assert.That(Row(forOperators, tenth).Part, Is.EqualTo(2));
            Assert.That(forOperators.Audiences.Select(audience => audience.Id), Is.EqualTo(new[] { Customers, Operators }));
            Assert.That(Row(paymentsEmpty, payment).AreaId, Is.EqualTo(Search));
            Assert.That(Row(paymentsEmpty, payment).Part, Is.EqualTo(1));
            Assert.That(paymentsEmpty.Areas.Select(area => area.Id), Is.EqualTo(new[] { Checkout, Search }));
            Assert.That(paymentsEmpty.ReleaseAreas.Select(area => area.AreaId), Does.Not.Contain(Payments));
            Assert.That(Keys(paymentsEmpty), Is.EquivalentTo(all));
            Assert.That(retired.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), retired.Content);
            Assert.That(KeysIn(checkoutRetired, null, 1), Is.EquivalentTo(checkout));
            Assert.That(checkoutRetired.Areas.Select(area => area.Id), Is.EqualTo(new[] { Search }));
            Assert.That(checkoutRetired.ReleaseAreas.Select(area => area.AreaId), Does.Not.Contain(Checkout));
            Assert.That(Keys(checkoutRetired), Is.EquivalentTo(all));
        });
    }

    [Test, Category("AC16"), Category("TP-023")]
    public async Task Should_RecordTheCutOnEveryIssueAndInTheAuditTrail()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var cutIssue = await TaskInAsync(backend, "Card form");
        var heldBack = await TaskInAsync(backend, "Refund screen");
        var targeting = await FileAsync("Task", "Card saved for later");
        await TargetingAsync(targeting, backend);
        var seen = Keys((await ManagerCuts.PreviewAsync(backend.Release, Cancellation)).Contents);
        var refused = await ManagerCuts.CutRawAsync(backend.Release, CutBodies.Of(seen, [], "2.4.0", null), Cancellation);
        var trailAfterRefusal = await CutTrailAsync();
        var history = new ApplyProbe(Suite.SuperuserConnectionString, World.Company);
        var cutBefore = await history.HistoryAsync(cutIssue, Cancellation);
        var heldBefore = await history.HistoryAsync(heldBack, Cancellation);
        var movedBefore = await history.HistoryAsync(targeting, Cancellation);

        await ManagerCuts.CutAsync(backend.Release, CutBodies.Of(seen, [heldBack], null, null), Cancellation);

        var cutAdded = (await history.HistoryAsync(cutIssue, Cancellation)).Except(cutBefore).ToList();
        var heldAdded = (await history.HistoryAsync(heldBack, Cancellation)).Except(heldBefore).ToList();
        var movedAdded = (await history.HistoryAsync(targeting, Cancellation)).Except(movedBefore).ToList();
        var trail = await CutTrailAsync();
        Assert.Multiple(() =>
        {
            AssertProblem(refused, HttpStatusCode.Conflict, "release-version-taken");
            Assert.That(trailAfterRefusal, Is.Empty);
            Assert.That(
                cutAdded.Select(entry => (entry.Action, entry.ActorUserId)),
                Does.Contain(("issue.release_cut", (Guid?)World.Manager.Id)));
            Assert.That(
                heldAdded.Select(entry => (entry.Action, entry.ActorUserId)),
                Does.Contain(("issue.release_held_back", (Guid?)World.Manager.Id)));
            Assert.That(heldAdded.Select(entry => entry.Action), Does.Not.Contain("issue.release_cut"));
            Assert.That(movedAdded, Is.Not.Empty);
            Assert.That(movedAdded.Select(entry => entry.Action), Does.Not.Contain("issue.release_cut"));
            Assert.That(trail.Select(entry => entry.ActorUserId), Is.EqualTo(new[] { (Guid?)World.Manager.Id }));
            Assert.That(trail.SelectMany(entry => entry.TargetIds), Does.Contain(backend.Release));
        });
    }

    /// <summary>The three operations as another company's Manager and as a member of Acme with no grant.</summary>
    private async Task<IReadOnlyList<HttpStatusCode>> AskAsStrangersAsync(Guid releaseId, CaseBody body)
    {
        var statuses = new List<HttpStatusCode>();
        foreach (var stranger in new[] { World.Outsider, World.NoGrant })
        {
            var cuts = CutsAs(stranger);
            statuses.Add((await cuts.PreviewRawAsync(releaseId, Cancellation)).StatusCode);
            statuses.Add((await cuts.CutRawAsync(releaseId, body, Cancellation)).StatusCode);
            statuses.Add((await cuts.ContentsRawAsync(releaseId, Cancellation)).StatusCode);
        }

        return statuses;
    }

    /// <summary>A person's correction of one value of an issue of the release, then its contents as they read after it.</summary>
    private async Task<ReleaseContents> CorrectAsync(Guid releaseId, string key, string member, Guid value)
    {
        await Api.Issues(World.Member.Token).UpdateAsync(key, new CaseBody().With(member, value), Cancellation);
        return await ContentsAsync(releaseId);
    }

    private async Task<IReadOnlyList<AuditEvent>> CutTrailAsync()
    {
        var page = await Api.AuditEvents(World.Manager.Token).ProjectTrailAsync(
            World.Project, new AuditTrailQuery(Size: 100, Action: "release.cut"), Cancellation);
        return page.Items;
    }
}
