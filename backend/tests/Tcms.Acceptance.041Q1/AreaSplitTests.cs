using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>
/// Splitting large areas through the cut and the project's limit (spec, AC12 and AC13's limit). The expected parts are the literals of
/// the spec's cases; the split's own table is unit-tested.
/// </summary>
public sealed class AreaSplitTests : CutTest
{
    [Test, Category("AC12"), Category("TP-016")]
    public async Task Should_SplitAnAreaOverNine_KeepingAStorysIssuesTogether_When_TheProjectHasNoSettings()
    {
        await SqlAsync("DELETE FROM project_settings WHERE project_id = @project", ("project", World.Project));
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var checkout = await TasksInAsync(backend, 9, Checkout, Customers);
        var story = await FileAsync("Story", "Saved cards", Payments, Customers);
        var ofTheStory = new List<string>();
        for (var number = 1; number <= 5; number++)
        {
            var key = await FileAsync("Sub-task", $"Saved card {number}", Payments, Customers, story);
            await InAsync(key, backend);
            ofTheStory.Add(key);
        }

        var epic = await FileAsync("Epic", "Refunds");
        var ofTheEpic = new List<string>();
        for (var number = 1; number <= 5; number++)
        {
            var key = await FileAsync("Story", $"Refund {number}", Payments, Customers, epic);
            await InAsync(key, backend);
            ofTheEpic.Add(key);
        }

        var noArea = await TasksInAsync(backend, 10, null, Customers);

        var result = await CutAsync(backend.Release);

        var contents = result.Contents;
        Assert.Multiple(() =>
        {
            Assert.That(Keys(contents), Has.Length.EqualTo(29).And.Unique);
            Assert.That(PartSizes(contents, Checkout), Is.EqualTo(new[] { 9 }));
            Assert.That(KeysIn(contents, Checkout, 1), Is.EquivalentTo(checkout));
            Assert.That(PartSizes(contents, Payments), Is.EqualTo(new[] { 5, 5 }));
            Assert.That(KeysIn(contents, Payments, 1), Is.EquivalentTo(ofTheStory));
            Assert.That(KeysIn(contents, Payments, 2), Is.EquivalentTo(ofTheEpic));
            Assert.That(PartSizes(contents, null), Is.EqualTo(new[] { 9, 1 }));
            Assert.That(KeysIn(contents, null, 1), Is.EquivalentTo(noArea.Take(9)));
            Assert.That(KeysIn(contents, null, 2), Is.EqualTo(new[] { noArea[9] }));
            Assert.That(
                contents.ReleaseAreas.Select(area => (area.AreaId, area.Part)),
                Is.EquivalentTo(new (Guid?, int)[] { (Checkout, 1), (Payments, 1), (Payments, 2), (null, 1), (null, 2) }));
        });
    }

    [Test, Category("AC13"), Category("TP-017")]
    public async Task Should_SplitTheNextCutByTheManagersLimit_And_LeaveEarlierCutsAlone()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        await TasksInAsync(backend, 10, Checkout, Customers);
        var first = await CutAsync(backend.Release);
        var manager = Api.Projects(World.Manager.Token);

        var byTheMember = await Api.Projects(World.Member.Token)
            .SaveSettingsRawAsync(World.Project, CutBodies.SettingsWithLimit(2), Cancellation);
        var untouched = await LimitAsync();
        var set = await manager.SaveSettingsRawAsync(World.Project, CutBodies.SettingsWithLimit(4), Cancellation);
        var leftOut = await manager.SaveSettingsRawAsync(World.Project, CutBodies.Settings(), Cancellation);
        var zero = await manager.SaveSettingsRawAsync(World.Project, CutBodies.SettingsWithLimit(0), Cancellation);
        var tooMany = await manager.SaveSettingsRawAsync(World.Project, CutBodies.SettingsWithLimit(101), Cancellation);
        var kept = await LimitAsync();
        var second = new StackIds(backend.Stack, first.Next.Id);
        await TasksInAsync(second, 10, Checkout, Customers);
        var byFour = await CutAsync(second.Release);
        var off = await manager.SaveSettingsRawAsync(World.Project, CutBodies.SettingsWithLimit(null), Cancellation);
        var none = await LimitAsync();
        var third = new StackIds(backend.Stack, byFour.Next.Id);
        await TasksInAsync(third, 10, Checkout, Customers);
        var unsplit = await CutAsync(third.Release);
        var earlier = await ContentsAsync(backend.Release);

        Assert.Multiple(() =>
        {
            Assert.That(PartSizes(first.Contents, Checkout), Is.EqualTo(new[] { 9, 1 }));
            Assert.That(byTheMember.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byTheMember.Content);
            Assert.That(untouched, Is.EqualTo(9));
            Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.OK), set.Content);
            Assert.That(leftOut.StatusCode, Is.EqualTo(HttpStatusCode.OK), leftOut.Content);
            Assert.That(zero.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), zero.Content);
            Assert.That(tooMany.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), tooMany.Content);
            Assert.That(kept, Is.EqualTo(4));
            Assert.That(PartSizes(byFour.Contents, Checkout), Is.EqualTo(new[] { 4, 4, 2 }));
            Assert.That(off.StatusCode, Is.EqualTo(HttpStatusCode.OK), off.Content);
            Assert.That(none, Is.Null);
            Assert.That(PartSizes(unsplit.Contents, Checkout), Is.EqualTo(new[] { 10 }));
            Assert.That(PartSizes(earlier, Checkout), Is.EqualTo(new[] { 9, 1 }));
        });
    }

    private async Task<int?> LimitAsync()
    {
        var settings = await Api.Projects(World.Manager.Token).SettingsAsync(World.Project, Cancellation);
        return settings.ReleaseAreaLimit;
    }
}
