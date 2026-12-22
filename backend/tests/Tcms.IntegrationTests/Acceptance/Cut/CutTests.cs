using System.Globalization;
using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>
/// The cut itself (spec <c>docs/specs/2026-12-20-cut-a-release-design.md</c>, AC1, AC3, AC6, AC7, AC11's carried owner and AC18), and who
/// may not make one.
/// </summary>
public sealed class CutTests : CutTest
{
    [Test, Category("AC1"), Category("TP-004")]
    public async Task Should_CutTheReleaseAndOpenTheNext_When_TheManagerCuts()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.0.0");
        var done = await TaskInAsync(backend, "Card declined twice");
        var targeting = await FileAsync("Task", "Card saved for later");
        await TargetingAsync(targeting, backend);
        await TaskInAsync(frontend, "Card form");
        var seen = Keys((await ManagerCuts.PreviewAsync(backend.Release, Cancellation)).Contents);

        var taken = await ManagerCuts.CutRawAsync(backend.Release, CutBodies.Of(seen, [], "2.4.0", null), Cancellation);
        var linesAfterTaken = await ReleaseLinesAsync();
        var first = await ManagerCuts.CutAsync(backend.Release, CutBodies.Of(seen, [], null, null), Cancellation);
        var second = await CutAsync(frontend.Release, nextVersion: "3.0.0", nextTargetDate: "2027-01-15");
        var again = await ManagerCuts.CutRawAsync(backend.Release, CutBodies.Of(seen, [], null, null), Cancellation);

        var release = await Api.Releases(World.Manager.Token).GetAsync(backend.Release, Cancellation);
        var moved = await PlacementAsync(targeting);
        var stayed = await PlacementAsync(done);
        var lines = await ReleaseLinesAsync();
        Assert.Multiple(() =>
        {
            AssertProblem(taken, HttpStatusCode.Conflict, "release-version-taken");
            Assert.That(linesAfterTaken, Is.EqualTo(new[] { "Backend 2.4.0 OPEN", "Frontend 1.0.0 OPEN", "Main 1.0.0 OPEN" }));
            Assert.That(release.Status, Is.EqualTo(ReleaseStatus.CUT));
            Assert.That(release.CutAt, Is.EqualTo(TargetNow));
            Assert.That(first.Contents.Status, Is.EqualTo(ReleaseStatus.CUT));
            Assert.That(first.Contents.CutAt, Is.EqualTo(TargetNow));
            Assert.That(first.Contents.CutBy?.Id, Is.EqualTo(World.Manager.Id));
            Assert.That(first.Next.Status, Is.EqualTo(ReleaseStatus.OPEN));
            Assert.That(first.Next.StackId, Is.EqualTo(backend.Stack));
            Assert.That(first.Next.Version, Is.EqualTo("2.5.0"));
            Assert.That(first.Next.TargetDate, Is.Null);
            Assert.That(second.Next.Version, Is.EqualTo("3.0.0"));
            Assert.That(second.Next.TargetDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Is.EqualTo("2027-01-15"));
            AssertProblem(again, HttpStatusCode.UnprocessableEntity, "release-not-open");
            Assert.That(moved.ReleaseId, Is.EqualTo(first.Next.Id));
            Assert.That(moved.IncludedAt, Is.Null);
            Assert.That(stayed.ReleaseId, Is.EqualTo(backend.Release));
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.4.0 CUT", "Backend 2.5.0 OPEN", "Frontend 1.0.0 CUT", "Frontend 3.0.0 OPEN", "Main 1.0.0 OPEN",
                }));
        });
    }

    [Test, Category("AC3"), Category("TP-005")]
    public async Task Should_CutExactlyWhatWasShownMinusWhatWasHeldBack()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var heldBug = await FileAsync("Bug", "Card declined twice");
        var heldStory = await FileAsync("Story", "Pay with a saved card");
        var heldTaskOne = await FileAsync("Sub-task", "Store the card", parentKey: heldStory);
        var heldTaskTwo = await FileAsync("Sub-task", "List the cards", parentKey: heldStory);
        var targetingStory = await FileAsync("Story", "Refunds to a card");
        var taskOfTargetingStory = await FileAsync("Sub-task", "Refund screen", parentKey: targetingStory);
        var includedStory = await FileAsync("Story", "Receipts");
        var targetingTask = await FileAsync("Sub-task", "Receipt by post", parentKey: includedStory);
        var task = await FileAsync("Task", "Card logo");
        foreach (var key in new[] { heldBug, heldStory, heldTaskOne, heldTaskTwo, taskOfTargetingStory, includedStory, task })
        {
            await InAsync(key, backend);
            await DoneAsync(key);
        }

        await TargetingAsync(targetingStory, backend);
        await TargetingAsync(targetingTask, backend);
        var seen = Keys((await ManagerCuts.PreviewAsync(backend.Release, Cancellation)).Contents);

        var result = await ManagerCuts.CutAsync(
            backend.Release, CutBodies.Of(seen, [heldBug, heldStory], null, null), Cancellation);

        var contents = await ContentsAsync(backend.Release);
        var next = result.Next.Id;
        var held = new List<IssuePlacement>();
        var heldStatuses = new List<string>();
        foreach (var key in new[] { heldBug, heldStory, heldTaskOne, heldTaskTwo })
        {
            held.Add(await PlacementAsync(key));
            heldStatuses.Add((await Api.Issues(World.Manager.Token).GetAsync(key, Cancellation)).Status.Name);
        }

        var stayed = new List<IssuePlacement>();
        foreach (var key in new[] { taskOfTargetingStory, includedStory, task })
        {
            stayed.Add(await PlacementAsync(key));
        }

        var movedOn = new[] { await PlacementAsync(targetingStory), await PlacementAsync(targetingTask) };
        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EquivalentTo(new[] { heldBug, heldStory, taskOfTargetingStory, includedStory, task }));
            Assert.That(Keys(contents), Is.EquivalentTo(new[] { taskOfTargetingStory, includedStory, task }));
            Assert.That(held.Select(placement => placement.ReleaseId), Is.All.EqualTo(next));
            Assert.That(held.Select(placement => placement.IncludedAt), Is.All.Not.Null);
            Assert.That(heldStatuses, Is.All.EqualTo("Done"));
            Assert.That(stayed.Select(placement => placement.ReleaseId), Is.All.EqualTo(backend.Release));
            Assert.That(movedOn.Select(placement => placement.ReleaseId), Is.All.EqualTo(next));
            Assert.That(movedOn.Select(placement => placement.IncludedAt), Is.All.Null);
        });
    }

    [Test, Category("AC11"), Category("TP-006")]
    public async Task Should_CarryEachAreasOwner_From_TheStacksPreviousCut()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.0.0");
        var leaver = await Seed.TrackerMemberAsync(World.Company, "Olga Owner", RoleIds.Member, [World.Project], Cancellation);
        var older = await CutReleaseAsync(backend, "2.2.0", daysAgo: 30);
        await OwnedAreaAsync(older, Checkout, World.Manager.Id);
        var previous = await CutReleaseAsync(backend, "2.3.0", daysAgo: 7);
        await OwnedAreaAsync(previous, Checkout, World.Member.Id);
        await OwnedAreaAsync(previous, Payments, leaver);
        await OwnedAreaAsync(previous, null, World.Manager.Id);
        var otherStack = await CutReleaseAsync(frontend, "0.9.0", daysAgo: 1);
        await OwnedAreaAsync(otherStack, Search, World.Member.Id);
        await TaskInAsync(backend, "Card form", Checkout);
        await TaskInAsync(backend, "Refund screen", Payments);
        await TaskInAsync(backend, "Find a card", Search);
        await TaskInAsync(backend, "Card logo");
        await Seed.RevokeProjectGrantsAsync(World.Company, leaver, World.Project, Cancellation);

        var result = await CutAsync(backend.Release);

        Assert.That(
            result.Contents.ReleaseAreas.Select(area => (area.AreaId, area.Part, area.Owner?.Id)),
            Is.EquivalentTo(new (Guid?, int, Guid?)[]
            {
                (Checkout, 1, World.Member.Id),
                (Payments, 1, null),
                (Search, 1, null),
                (null, 1, World.Manager.Id),
            }));
    }

    [Test, Category("AC18"), Category("TP-007")]
    public async Task Should_NameTheEarlierCutStillInTesting_And_CutAgain()
    {
        var backend = await Flow.StackAsync("Backend", "2.6.0");
        var inTesting = await CutReleaseAsync(backend, "2.5.0", daysAgo: 7);
        await Seed.ClosedReleaseRowAsync(
            World.Company, World.Project, backend.Stack, "2.4.0", TargetNow.AddDays(-30), TargetNow.AddDays(-20), Cancellation);
        await TaskInAsync(backend, "Card form");

        var preview = await ManagerCuts.PreviewAsync(backend.Release, Cancellation);
        var result = await ManagerCuts.CutAsync(
            backend.Release, CutBodies.Of(Keys(preview.Contents), [], null, null), Cancellation);

        var lines = await ReleaseLinesAsync();
        Assert.Multiple(() =>
        {
            Assert.That(
                preview.InTesting.Select(release => (release.ReleaseId, release.Version)),
                Is.EqualTo(new[] { (inTesting, "2.5.0") }));
            Assert.That(result.Next.Version, Is.EqualTo("2.7.0"));
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.4.0 CLOSED closed", "Backend 2.5.0 CUT", "Backend 2.6.0 CUT", "Backend 2.7.0 OPEN", "Main 1.0.0 OPEN",
                }));
        });
    }

    [Test, Category("AC7"), Category("TP-011")]
    public async Task Should_Answer422ReleaseEmpty_When_NothingWouldGoToTesting()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var empty = await ManagerCuts.PreviewAsync(backend.Release, Cancellation);

        var noIssue = await ManagerCuts.CutRawAsync(backend.Release, CutBodies.Of([], [], null, null), Cancellation);
        var only = await TaskInAsync(backend, "Card form");
        var allHeld = await ManagerCuts.CutRawAsync(backend.Release, CutBodies.Of([only], [only], null, null), Cancellation);
        var linesAfterRefusals = await ReleaseLinesAsync();
        var placement = await PlacementAsync(only);
        var cut = await ManagerCuts.CutAsync(backend.Release, CutBodies.Of([only], [], null, null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(empty.Contents.Issues, Is.Empty);
            AssertProblem(noIssue, HttpStatusCode.UnprocessableEntity, "release-empty");
            AssertProblem(allHeld, HttpStatusCode.UnprocessableEntity, "release-empty");
            Assert.That(linesAfterRefusals, Is.EqualTo(new[] { "Backend 2.4.0 OPEN", "Main 1.0.0 OPEN" }));
            Assert.That(placement.ReleaseId, Is.EqualTo(backend.Release));
            Assert.That(Keys(cut.Contents), Is.EqualTo(new[] { only }));
        });
    }

    [Test, Category("AC1"), Category("TP-012")]
    public Task Should_Answer403_When_AMemberPreviewsOrCuts() => AssertMayNotCutAsync(World.Member);

    [Test, Category("AC1"), Category("TP-013")]
    public Task Should_Answer403_When_AManagersAssistantPreviewsOrCuts() => AssertMayNotCutAsync(World.ManagerAssistant);

    [Test, Category("AC1"), Category("TP-014")]
    public Task Should_Answer403_When_ACiCredentialPreviewsOrCuts() => AssertMayNotCutAsync(World.Ci);

    [Test, Category("AC6"), Category("TP-024")]
    public async Task Should_Answer409ReleaseChanged_Only_When_TheSetOfIssuesChanged()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var shown = await TaskInAsync(backend, "Card form");
        var targeting = await FileAsync("Task", "Card saved for later");
        await TargetingAsync(targeting, backend);
        var before = Keys((await ManagerCuts.PreviewAsync(backend.Release, Cancellation)).Contents);
        var added = await FileAsync("Task", "Card logo");
        var issues = Api.Issues(World.Member.Token);
        await issues.UpdateAsync(added, new CaseBody().With("stackId", backend.Stack), Cancellation);
        await issues.IncludeAsync(added, Cancellation);

        var stale = await ManagerCuts.CutRawAsync(backend.Release, CutBodies.Of(before, [], null, null), Cancellation);
        var after = Keys((await ManagerCuts.PreviewAsync(backend.Release, Cancellation)).Contents);
        var notShown = await ManagerCuts.CutRawAsync(backend.Release, CutBodies.Of(after, [targeting], null, null), Cancellation);
        var linesAfterRefusals = await ReleaseLinesAsync();
        await issues.UpdateAsync(shown, new CaseBody().With("title", "Card declined twice"), Cancellation);
        var cut = await ManagerCuts.CutAsync(backend.Release, CutBodies.Of(after, [], null, null), Cancellation);

        Assert.Multiple(() =>
        {
            AssertProblem(stale, HttpStatusCode.Conflict, "release-changed");
            Assert.That(after, Is.EquivalentTo(new[] { shown, added }));
            Assert.That(notShown.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), notShown.Content);
            Assert.That(linesAfterRefusals, Is.EqualTo(new[] { "Backend 2.4.0 OPEN", "Main 1.0.0 OPEN" }));
            Assert.That(Keys(cut.Contents), Is.EquivalentTo(new[] { shown, added }));
            Assert.That(Row(cut.Contents, shown).Title, Is.EqualTo("Card declined twice"));
        });
    }

    /// <summary>The Manager's preview answers, then <paramref name="actor"/>'s preview and cut of the same release are refused and change nothing.</summary>
    private async Task AssertMayNotCutAsync(StackActor actor)
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await TaskInAsync(backend, "Card form");
        var seen = Keys((await ManagerCuts.PreviewAsync(backend.Release, Cancellation)).Contents);

        var preview = await CutsAs(actor).PreviewRawAsync(backend.Release, Cancellation);
        var cut = await CutsAs(actor).CutRawAsync(backend.Release, CutBodies.Of(seen, [], null, null), Cancellation);

        var lines = await ReleaseLinesAsync();
        var placement = await PlacementAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(preview.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), preview.Content);
            Assert.That(cut.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), cut.Content);
            Assert.That(lines, Is.EqualTo(new[] { "Backend 2.4.0 OPEN", "Main 1.0.0 OPEN" }));
            Assert.That(placement.ReleaseId, Is.EqualTo(backend.Release));
        });
    }

    /// <summary>An earlier cut of <paramref name="of"/>, written past the API: no operation could make one before plan 041.</summary>
    private Task<Guid> CutReleaseAsync(StackIds of, string version, int daysAgo) =>
        Seed.CutReleaseRowAsync(World.Company, World.Project, of.Stack, version, TargetNow.AddDays(-daysAgo), Cancellation);

    private Task OwnedAreaAsync(Guid releaseId, Guid? areaId, Guid ownerId) =>
        SqlAsync(
            """
            INSERT INTO release_area (id, company_id, release_id, area_id, part, owner_id)
            VALUES (@id, @company, @release, CAST(@area AS uuid), 1, @owner)
            """,
            ("id", Ids.NewId()),
            ("company", World.Company),
            ("release", releaseId),
            ("area", areaId),
            ("owner", ownerId));
}
