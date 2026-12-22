using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// Needs at the production mark and at closing (spec <c>docs/specs/2026-12-20-test-and-close-a-release-design.md</c>, AC19): a need is
/// unmet when the needed issue has failed, or is not taking the same step and its stage is below the one being taken. The cases'
/// <c>STK-11 needs STK-2</c> runs from <c>Frontend 3.1.0</c> to <c>Backend 2.4.0</c>.
/// </summary>
public sealed class NeedsAtStepTests : StepTest
{
    [Test, Category("AC19"), Category("TP-058")]
    public async Task Should_AskAtTheMark_When_TheNeededIssueIsBehindProductionOrHasFailed()
    {
        var shop = await StepShopAsync();
        var web = await StepWebShopAsync();
        var backend = shop.Backend.Release;
        var frontend = web.Frontend.Release;
        await Tester(backend).PassAsync(shop[2]);
        await Tester(frontend).PassAsync(web.Eleven, web.Twelve);
        var backendUnpassed = shop.Of(1, 3, 4, 5, 8, 9, 10);
        var upcoming = await TaskInAsync(new StackIds(web.Frontend.Stack, web.NextReleaseId), "Web: currency switch");
        await StepNeedAsync(web.Eleven, shop[2]);
        await StepNeedAsync(shop[6], upcoming);
        var steps = MemberSteps;

        var beforeCut = await Rows.SnapshotAsync(Cancellation);
        var neededCut = await steps.MarkRawAsync(frontend, StepBodies.Step([]), Cancellation);
        var taskNeedsOpen = await steps.MarkRawAsync(backend, StepBodies.Step(backendUnpassed), Cancellation);
        var afterCut = await Rows.SnapshotAsync(Cancellation);
        await steps.MarkAsync(backend, StepBodies.Step(backendUnpassed, [(shop[6], upcoming)]), Cancellation);
        var neededInProduction = await StepMarkAsync(frontend);
        await steps.UnmarkAsync(frontend, Cancellation);

        await Tester(backend).FailAsync(shop[2], "Receipt total is wrong");
        var neededFailed = await steps.MarkRawAsync(frontend, StepBodies.Step([]), Cancellation);
        await Tester(backend).PassAsync(shop[2]);

        await StepSmokeAsync(backend);
        await steps.CloseAsync(backend, StepBodies.Step(backendUnpassed, [(shop[6], upcoming)]), Cancellation);
        var neededClosed = await StepMarkAsync(frontend);
        await steps.UnmarkAsync(frontend, Cancellation);

        var inNoRelease = await StepUnreleasedAsync("API: currency", shop.Backend.Stack);
        var inOpenRelease = await TaskInAsync(new StackIds(shop.Backend.Stack, shop.NextReleaseId), "API: export");
        await DoneAsync(inOpenRelease);
        await StepNeedAsync(web.Eleven, inNoRelease);
        await StepNeedAsync(web.Eleven, inOpenRelease);
        var neededBehind = await steps.MarkRawAsync(frontend, StepBodies.Step([]), Cancellation);
        var oneAcknowledged = await steps.MarkRawAsync(
            frontend, StepBodies.Step([], [(web.Eleven, inNoRelease)]), Cancellation);
        var unmarked = await ContentsAsync(frontend);
        var acknowledged = await steps.MarkAsync(
            frontend, StepBodies.Step([], [(web.Eleven, inNoRelease), (web.Eleven, inOpenRelease)]), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(StepAnswers.Of(neededCut), Is.EqualTo("409 release-needs-unmet"), neededCut.Content);
            Assert.That(StepAnswers.Detail(neededCut), Does.Contain(web.Eleven).And.Contain(shop[2]), "needed only cut");
            Assert.That(StepAnswers.Of(taskNeedsOpen), Is.EqualTo("409 release-needs-unmet"), taskNeedsOpen.Content);
            Assert.That(StepAnswers.Detail(taskNeedsOpen), Does.Contain(shop[6]).And.Contain(upcoming), "a story's task needs");
            Assert.That(afterCut, Is.EqualTo(beforeCut), "no mark");
            Assert.That(neededInProduction.ProductionAt, Is.EqualTo(TargetNow), "needed in production: nothing asked");
            Assert.That(StepAnswers.Of(neededFailed), Is.EqualTo("409 release-needs-unmet"), neededFailed.Content);
            Assert.That(StepAnswers.Detail(neededFailed), Does.Contain(web.Eleven).And.Contain(shop[2]), "failed, though in production");
            Assert.That(neededClosed.ProductionAt, Is.EqualTo(TargetNow), "needed closed: nothing asked");
            Assert.That(StepAnswers.Of(neededBehind), Is.EqualTo("409 release-needs-unmet"), neededBehind.Content);
            Assert.That(StepAnswers.Detail(neededBehind), Does.Contain(inNoRelease).And.Contain(inOpenRelease), "in no release, in an open one");
            Assert.That(StepAnswers.Of(oneAcknowledged), Is.EqualTo("409 release-needs-unmet"), oneAcknowledged.Content);
            Assert.That(unmarked.ProductionAt, Is.Null);
            Assert.That(acknowledged.Releases[0].ProductionAt, Is.EqualTo(TargetNow), "every pair acknowledged");
        });
    }

    [Test, Category("AC19"), Category("TP-059")]
    public async Task Should_AskAgainAtTheClose_When_TheNeededReleaseIsOnlyInProductionOrANeedWasAddedSince()
    {
        var shop = await StepShopAsync();
        var web = await StepWebShopAsync();
        var backend = shop.Backend.Release;
        var frontend = web.Frontend.Release;
        await Tester(backend).PassAsync(shop[2]);
        await Tester(frontend).PassAsync(web.Eleven, web.Twelve);
        var backendUnpassed = shop.Of(1, 3, 4, 5, 8, 9, 10);
        var inNoRelease = await StepUnreleasedAsync("API: currency", shop.Backend.Stack);
        await StepNeedAsync(web.Eleven, shop[2]);
        var shown = (web.Eleven, shop[2]);
        var added = (web.Twelve, inNoRelease);
        var steps = MemberSteps;
        await steps.MarkAsync(frontend, StepBodies.Step([], [shown]), Cancellation);
        await StepSmokeAsync(frontend);

        var beforeCut = await Rows.SnapshotAsync(Cancellation);
        var neededCut = await steps.CloseRawAsync(frontend, StepBodies.Step([]), Cancellation);
        var afterCut = await Rows.SnapshotAsync(Cancellation);
        await StepMarkAsync(backend, backendUnpassed);
        await StepSmokeAsync(backend);
        var neededInProduction = await steps.CloseRawAsync(frontend, StepBodies.Step([]), Cancellation);
        await StepNeedAsync(web.Twelve, inNoRelease);
        var beforeAdded = await Rows.SnapshotAsync(Cancellation);
        var addedSince = await steps.CloseRawAsync(frontend, StepBodies.Step([], [shown]), Cancellation);
        var afterAdded = await Rows.SnapshotAsync(Cancellation);
        var neededSide = await StepCloseAsync(backend, backendUnpassed);
        var neededClosed = await steps.CloseAsync(frontend, StepBodies.Step([], [added]), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(StepAnswers.Of(neededCut), Is.EqualTo("409 release-needs-unmet"), neededCut.Content);
            Assert.That(StepAnswers.Detail(neededCut), Does.Contain(web.Eleven).And.Contain(shop[2]), "needed only cut");
            Assert.That(afterCut, Is.EqualTo(beforeCut), "nothing closed");
            Assert.That(StepAnswers.Of(neededInProduction), Is.EqualTo("409 release-needs-unmet"), neededInProduction.Content);
            Assert.That(
                StepAnswers.Detail(neededInProduction),
                Does.Contain(web.Eleven).And.Contain(shop[2]),
                "needed only in production");
            Assert.That(StepAnswers.Of(addedSince), Is.EqualTo("409 release-needs-unmet"), addedSince.Content);
            Assert.That(StepAnswers.Detail(addedSince), Does.Contain(web.Twelve).And.Contain(inNoRelease), "added since");
            Assert.That(afterAdded, Is.EqualTo(beforeAdded));
            Assert.That(neededSide.Status, Is.EqualTo(ReleaseStatus.CLOSED), "only the needing side asks");
            Assert.That(
                neededClosed.Releases[0].Status,
                Is.EqualTo(ReleaseStatus.CLOSED),
                "the needed release is closed: only the added pair had to be acknowledged");
        });
    }

    [Test, Category("AC19"), Category("TP-060")]
    public async Task Should_TakeBothReleasesOrNeither_When_AStepIsTakenJointly()
    {
        var shop = await StepShopAsync();
        var web = await StepWebShopAsync();
        var backend = shop.Backend.Release;
        var frontend = web.Frontend.Release;
        await Tester(backend).PassAsync(shop[2]);
        await Tester(frontend).PassAsync(web.Eleven, web.Twelve);
        await StepNeedAsync(web.Eleven, shop[2]);
        var backendUnpassed = shop.Of(1, 3, 4, 5, 8, 9, 10);
        var oneShort = shop.Of(1, 3, 4, 5, 8, 9);
        var both = StepBodies.Step([], also: [(backend, backendUnpassed)]);
        var backendShort = StepBodies.Step([], also: [(backend, oneShort)]);
        var steps = MemberSteps;

        var unstarted = await Rows.SnapshotAsync(Cancellation);
        var markShort = await steps.MarkRawAsync(frontend, backendShort, Cancellation);
        var afterMarkShort = await Rows.SnapshotAsync(Cancellation);
        var marked = await steps.MarkAsync(frontend, both, Cancellation);

        await StepSmokeAsync(backend);
        var beforeFrontendSmoke = await Rows.SnapshotAsync(Cancellation);
        var frontendUnsmoked = await steps.CloseRawAsync(frontend, both, Cancellation);
        var afterFrontendSmoke = await Rows.SnapshotAsync(Cancellation);
        await StepLetTimePassAsync();
        await steps.UnmarkAsync(backend, Cancellation);
        await StepMarkAsync(backend, backendUnpassed);
        await StepSmokeAsync(frontend);
        var beforeBackendSmoke = await Rows.SnapshotAsync(Cancellation);
        var backendUnsmoked = await steps.CloseRawAsync(frontend, both, Cancellation);
        var afterBackendSmoke = await Rows.SnapshotAsync(Cancellation);
        await StepSmokeAsync(backend);
        var ready = await Rows.SnapshotAsync(Cancellation);
        var listShort = await steps.CloseRawAsync(frontend, backendShort, Cancellation);
        var twice = await steps.CloseRawAsync(frontend, StepBodies.Step([], also: [(frontend, [])]), Cancellation);
        var elsewhere = await steps.CloseRawAsync(
            frontend, StepBodies.Step([], also: [(World.OtherMainRelease, [])]), Cancellation);
        var stillReady = await Rows.SnapshotAsync(Cancellation);
        var closed = await steps.CloseAsync(frontend, both, Cancellation);
        var records = await StepRecordsAsync("release.closed");
        var lines = await ReleaseLinesAsync();

        var later = await TaskInAsync(new StackIds(shop.Backend.Stack, shop.NextReleaseId), "API: currency");
        await DoneAsync(later);
        await CutAsync(shop.NextReleaseId);
        await Tester(shop.NextReleaseId).PassAsync(later);
        await StepMarkAsync(shop.NextReleaseId);
        await StepSmokeAsync(shop.NextReleaseId);
        var beforeFrozen = await Rows.SnapshotAsync(Cancellation);
        var alsoClosed = await steps.CloseRawAsync(
            shop.NextReleaseId, StepBodies.Step([], also: [(backend, backendUnpassed)]), Cancellation);
        var afterFrozen = await Rows.SnapshotAsync(Cancellation);

        var frontendNamed = StepAnswers.Detail(frontendUnsmoked);
        var backendNamed = StepAnswers.Detail(backendUnsmoked);
        Assert.That(marked.Releases, Has.Count.EqualTo(2));
        Assert.That(closed.Releases, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(StepAnswers.Of(markShort), Is.EqualTo("409 release-changed"), markShort.Content);
            Assert.That(afterMarkShort, Is.EqualTo(unstarted), "neither marked");
            Assert.That(marked.Releases.Select(each => each.ReleaseId), Is.EqualTo(new[] { frontend, backend }), "the path's first");
            Assert.That(marked.Releases.Select(each => each.ProductionAt), Is.All.EqualTo(TargetNow), "no need asked of the pair");
            Assert.That(StepAnswers.Of(frontendUnsmoked), Is.EqualTo("422 release-smoke-not-passed"), frontendUnsmoked.Content);
            Assert.That(frontendNamed, Does.Contain("Frontend").And.Contain("3.1.0"));
            Assert.That(afterFrontendSmoke, Is.EqualTo(beforeFrontendSmoke), "neither closed");
            Assert.That(StepAnswers.Of(backendUnsmoked), Is.EqualTo("422 release-smoke-not-passed"), backendUnsmoked.Content);
            Assert.That(backendNamed, Does.Contain("Backend").And.Contain("2.4.0"));
            Assert.That(afterBackendSmoke, Is.EqualTo(beforeBackendSmoke));
            Assert.That(StepAnswers.Of(listShort), Is.EqualTo("409 release-changed"), listShort.Content);
            Assert.That(StepAnswers.Of(twice), Is.EqualTo("400"), twice.Content);
            Assert.That(StepAnswers.Of(elsewhere), Is.EqualTo("404"), elsewhere.Content);
            Assert.That(stillReady, Is.EqualTo(ready), "neither closed");
            Assert.That(closed.Releases.Select(each => each.ReleaseId), Is.EqualTo(new[] { frontend, backend }));
            Assert.That(closed.Releases.Select(each => each.Status), Is.All.EqualTo(ReleaseStatus.CLOSED));
            Assert.That(records.SelectMany(row => row.TargetIds), Is.SupersetOf(new[] { frontend, backend }), "a close for each");
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.4.0 CLOSED closed", "Backend 2.5.0 OPEN", "Frontend 3.1.0 CLOSED closed", "Frontend 3.2.0 OPEN",
                    "Main 1.0.0 OPEN",
                }));
            Assert.That(StepAnswers.Of(alsoClosed), Is.EqualTo("422 release-frozen"), alsoClosed.Content);
            Assert.That(afterFrozen, Is.EqualTo(beforeFrozen), "the path's release stays as it was");
        });
    }

    [Test, Category("AC19"), Category("TP-061")]
    public async Task Should_CountAFailedNeededIssueAsBehindAtTheCut_Until_ItIsCarriedOverAndItsStageSpeaks()
    {
        var shop = await StepShopAsync();
        var backend = shop.Backend.Release;
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var needing = await TaskInAsync(frontend, "Web: refund button", Payments, Customers);
        await DoneAsync(needing);
        await StepNeedAsync(needing, shop[2]);
        var cuts = CutsAs(World.Manager);
        var cutBody = CutBodies.Of([needing], [], null, null);
        var unpassed = shop.Of(1, 2, 3, 4, 5, 8, 9, 10);

        await Tester(backend).FailAsync(shop[2], "Receipt total is wrong");
        var failed = await StepFirstNeedAsync(needing);
        var refusedCut = await cuts.CutRawAsync(frontend.Release, cutBody, Cancellation);
        await Tester(backend).PassAsync(shop[2]);
        var passed = await StepFirstNeedAsync(needing);
        await Tester(backend).FailAsync(shop[2], "Receipt total is wrong");
        await StepMarkAsync(backend, unpassed);
        await StepSmokeAsync(backend);
        await StepCloseAsync(backend, unpassed);
        var carried = await StepFirstNeedAsync(needing);
        var refusedAgain = await cuts.CutRawAsync(frontend.Release, cutBody, Cancellation);
        var uncut = await ContentsAsync(frontend.Release);

        Assert.Multiple(() =>
        {
            Assert.That(
                (failed.Key, failed.Failed, failed.Behind, failed.Stage),
                Is.EqualTo((shop[2], true, true, NeedStage.CUT)),
                "failed counts as behind");
            Assert.That(StepAnswers.Of(refusedCut), Is.EqualTo("409 release-needs-unmet"), refusedCut.Content);
            Assert.That(StepAnswers.Detail(refusedCut), Does.Contain(needing).And.Contain(shop[2]));
            Assert.That((passed.Failed, passed.Behind), Is.EqualTo((false, false)), "passed again");
            Assert.That(
                (carried.Failed, carried.Behind, carried.Stage),
                Is.EqualTo((false, true, NeedStage.NOT_IN_RELEASE)),
                "no verdict in its new release: its stage speaks");
            Assert.That(StepAnswers.Of(refusedAgain), Is.EqualTo("409 release-needs-unmet"), refusedAgain.Content);
            Assert.That(uncut.Status, Is.EqualTo(ReleaseStatus.OPEN));
        });
    }
}
