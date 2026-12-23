using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Media;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// <c>markInProduction</c>, <c>unmarkInProduction</c>, the smoke test and <c>closeRelease</c> (spec
/// <c>docs/specs/2026-12-20-test-and-close-a-release-design.md</c>, AC13 to AC18, with AC4, AC20, AC22 and AC23 where a step is concerned).
/// </summary>
public sealed class ProductionAndCloseTests : StepTest
{
    [Test, Category("AC13"), Category("AC14"), Category("AC16"), Category("TP-042")]
    public async Task Should_ShipTheReleaseAndSayWhoAndWhen_When_ItIsMarkedSmokeTestedAndClosed()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await StepPlainAsync(shop);

        var marked = await MemberSteps.MarkAsync(release, StepBodies.Step(shop.Of(2, 9, 10)), Cancellation);
        var smoke = await StepSmokeAsync(release);
        var closed = await MemberSteps.CloseAsync(release, StepBodies.Step(shop.Of(2, 9, 10)), Cancellation);
        var read = await ContentsAsync(release);
        var lines = await ReleaseLinesAsync();
        var placements = await StepPlacementsAsync(shop.Of(1, 2, 3, 4, 5, 6, 7, 8, 9, 10));

        Assert.That(marked.Releases, Has.Count.EqualTo(1));
        Assert.That(closed.Releases, Has.Count.EqualTo(1));
        var inProduction = marked.Releases[0];
        var shipped = closed.Releases[0];
        var stayed = (ReleaseId: (Guid?)release, Included: true);
        var carried = (ReleaseId: (Guid?)shop.NextReleaseId, Included: false);
        Assert.Multiple(() =>
        {
            Assert.That(inProduction.ReleaseId, Is.EqualTo(release));
            Assert.That(inProduction.Status, Is.EqualTo(ReleaseStatus.CUT), "production is a mark, not a state");
            Assert.That(inProduction.ProductionAt, Is.EqualTo(TargetNow));
            Assert.That(inProduction.ProductionBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(inProduction.SmokeTest, Is.Null);
            Assert.That(smoke.Result, Is.EqualTo(SmokeTestResult.PASS));
            Assert.That(smoke.Note, Is.Null);
            Assert.That(smoke.RecordedBy.Id, Is.EqualTo(World.Member.Id));
            Assert.That(smoke.RecordedAt, Is.EqualTo(TargetNow));
            Assert.That(shipped.Status, Is.EqualTo(ReleaseStatus.CLOSED));
            Assert.That(shipped.ClosedAt, Is.EqualTo(TargetNow));
            Assert.That(shipped.ClosedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(shipped.ProductionAt, Is.EqualTo(TargetNow));
            Assert.That(shipped.SmokeTest?.Id, Is.EqualTo(smoke.Id));
            Assert.That(read.Status, Is.EqualTo(ReleaseStatus.CLOSED), "read again");
            Assert.That(read.ClosedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(lines, Is.EqualTo(new[] { "Backend 2.4.0 CLOSED closed", "Backend 2.5.0 OPEN", "Main 1.0.0 OPEN" }));
            Assert.That(
                placements,
                Is.EqualTo(new[] { stayed, carried, stayed, stayed, stayed, stayed, stayed, stayed, stayed, stayed }),
                "only the failed issue moved");
        });
    }

    [Test, Category("AC13"), Category("AC15"), Category("AC18"), Category("TP-043")]
    public async Task Should_RefuseEachStep_When_TheReleaseIsInAStateItDoesNotBelongTo()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await Tester(release).PassAsync(shop.Of(1, 2, 3, 4, 5, 8, 9, 10));
        var steps = MemberSteps;

        var beforeOpen = await Rows.SnapshotAsync(Cancellation);
        var onOpen = await StepEveryStepAsync(steps, shop.NextReleaseId);
        var afterOpen = await Rows.SnapshotAsync(Cancellation);
        var unmarked = await steps.UnmarkRawAsync(release, Cancellation);
        var smoked = await steps.SmokeRawAsync(release, StepBodies.Smoke("PASS"), Cancellation);
        var closedEarly = await steps.CloseRawAsync(release, StepBodies.Step([]), Cancellation);
        var afterCut = await Rows.SnapshotAsync(Cancellation);
        await StepMarkAsync(release);
        var marked = await Rows.SnapshotAsync(Cancellation);
        var markedTwice = await steps.MarkRawAsync(release, StepBodies.Step([]), Cancellation);
        var afterTwice = await Rows.SnapshotAsync(Cancellation);
        await StepSmokeAsync(release);
        await StepCloseAsync(release);
        var shipped = await Rows.SnapshotAsync(Cancellation);
        var onClosed = await StepEveryStepAsync(steps, release);
        var afterClosed = await Rows.SnapshotAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(onOpen, Is.EqualTo(Enumerable.Repeat("422 release-not-cut", 4)), "open: mark, undo, smoke, close");
            Assert.That(afterOpen, Is.EqualTo(beforeOpen));
            Assert.That(
                new[] { StepAnswers.Of(unmarked), StepAnswers.Of(smoked), StepAnswers.Of(closedEarly) },
                Is.EqualTo(Enumerable.Repeat("422 release-not-in-production", 3)),
                "cut: undo, smoke, close");
            Assert.That(afterCut, Is.EqualTo(beforeOpen));
            Assert.That(StepAnswers.Of(markedTwice), Is.EqualTo("422 release-already-in-production"));
            Assert.That(afterTwice, Is.EqualTo(marked));
            Assert.That(onClosed, Is.EqualTo(Enumerable.Repeat("422 release-frozen", 4)), "closed: mark, undo, smoke, close");
            Assert.That(afterClosed, Is.EqualTo(shipped));
        });
    }

    [Test, Category("AC13"), Category("AC14"), Category("TP-044")]
    public async Task Should_DiscardTheSmokeTest_When_TheProductionMarkIsUndone()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await StepPlainAsync(shop);
        await StepMarkAsync(release, shop.Of(2, 9, 10));
        var first = await StepSmokeAsync(release);
        var before = await ContentsAsync(release);
        await StepLetTimePassAsync();

        var undone = await MemberSteps.UnmarkAsync(release, Cancellation);
        var again = await StepMarkAsync(release, shop.Of(2, 9, 10));
        var refused = await MemberSteps.CloseRawAsync(release, StepBodies.Step(shop.Of(2, 9, 10)), Cancellation);
        var second = await StepSmokeAsync(release);
        var history = await MemberSteps.SmokeListAsync(release, Cancellation);
        var closed = await StepCloseAsync(release, shop.Of(2, 9, 10));

        Assert.Multiple(() =>
        {
            Assert.That(before.ProductionAt, Is.EqualTo(TargetNow));
            Assert.That(before.ProductionBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(before.SmokeTest?.Id, Is.EqualTo(first.Id));
            Assert.That(undone.Status, Is.EqualTo(ReleaseStatus.CUT));
            Assert.That(undone.ProductionAt, Is.Null);
            Assert.That(undone.ProductionBy, Is.Null);
            Assert.That(undone.SmokeTest, Is.Null, "the smoke test goes with the mark");
            Assert.That(again.ProductionAt, Is.EqualTo(TargetNow));
            Assert.That(again.SmokeTest, Is.Null, "a new mark needs a new smoke test");
            Assert.That(StepAnswers.Of(refused), Is.EqualTo("422 release-smoke-not-passed"), refused.Content);
            Assert.That(history.Select(each => each.Id), Is.EqualTo(new[] { second.Id, first.Id }), "the history keeps both");
            Assert.That(closed.Status, Is.EqualTo(ReleaseStatus.CLOSED));
            Assert.That(closed.SmokeTest?.Id, Is.EqualTo(second.Id));
        });
    }

    [Test, Category("AC13"), Category("AC16"), Category("TP-045")]
    public async Task Should_MarkDespiteAFailedMustTestIssue_And_RefuseAList_ThatDiffersAsASet()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await StepPlainAsync(shop);
        await StepMustTestAsync(true, World.Member, shop[2]);
        var steps = MemberSteps;

        var before = await Rows.SnapshotAsync(Cancellation);
        var missing = await steps.MarkRawAsync(release, StepBodies.Step(shop.Of(2, 9)), Cancellation);
        var extra = await steps.MarkRawAsync(release, StepBodies.Step(shop.Of(2, 9, 10, 1)), Cancellation);
        var none = await steps.MarkRawAsync(release, StepBodies.Step([]), Cancellation);
        var after = await Rows.SnapshotAsync(Cancellation);
        var inOrder = await StepMarkAsync(release, shop.Of(2, 9, 10));
        await steps.UnmarkAsync(release, Cancellation);
        var reordered = await StepMarkAsync(release, shop.Of(10, 2, 9));

        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { StepAnswers.Of(missing), StepAnswers.Of(extra), StepAnswers.Of(none) },
                Is.EqualTo(Enumerable.Repeat("409 release-changed", 3)),
                "a key missing, a key too many, none");
            Assert.That(after, Is.EqualTo(before), "no mark");
            Assert.That(inOrder.ProductionAt, Is.EqualTo(TargetNow));
            Assert.That(inOrder.ProductionBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(inOrder.Testing.MustTestBlocking, Is.EqualTo(new[] { shop[2] }), "it warns, it never refuses");
            Assert.That(reordered.ProductionAt, Is.EqualTo(TargetNow), "the same keys in another order");
            Assert.That(reordered.Status, Is.EqualTo(ReleaseStatus.CUT));
        });
    }

    [Test, Category("AC14"), Category("TP-046")]
    public async Task Should_KeepOneCurrentSmokeTestAndEveryEarlierOne_When_ItIsRecordedAgain()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await Tester(release).PassAsync(shop.Of(1, 2, 3, 4, 5, 8, 9, 10));
        await StepMarkAsync(release);
        var steps = MemberSteps;

        var noNote = await steps.SmokeRawAsync(release, StepBodies.Smoke("FAIL"), Cancellation);
        var blankNote = await steps.SmokeRawAsync(release, StepBodies.Smoke("FAIL", "   "), Cancellation);
        var notTested = await steps.SmokeRawAsync(release, StepBodies.Smoke("NOT_TESTED", "No environment"), Cancellation);
        var replacingNothing = await steps.SmokeRawAsync(release, StepBodies.Smoke("PASS", replaces: Ids.NewId()), Cancellation);
        var nothing = await steps.SmokeListAsync(release, Cancellation);
        var failed = await steps.SmokeAsync(release, StepBodies.Smoke("FAIL", "Login page 500"), Cancellation);
        var whileFailed = await ContentsAsync(release);
        var blocked = await steps.CloseRawAsync(release, StepBodies.Step([]), Cancellation);
        var unnamed = await steps.SmokeRawAsync(release, StepBodies.Smoke("PASS"), Cancellation);
        var passed = await steps.SmokeAsync(release, StepBodies.Smoke("PASS", replaces: failed.Id), Cancellation);
        var stale = await steps.SmokeRawAsync(release, StepBodies.Smoke("PASS", replaces: failed.Id), Cancellation);
        var history = await steps.SmokeListAsync(release, Cancellation);
        var current = await ContentsAsync(release);
        var closed = await StepCloseAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { StepAnswers.Of(noNote), StepAnswers.Of(blankNote), StepAnswers.Of(notTested) },
                Is.EqualTo(new[] { "400", "400", "400" }),
                "failed with no note, a blank one, a result a smoke test has not");
            Assert.That(StepAnswers.Of(replacingNothing), Is.EqualTo("409 check-changed"), replacingNothing.Content);
            Assert.That(nothing, Is.Empty, "a refusal records nothing");
            Assert.That(failed.Result, Is.EqualTo(SmokeTestResult.FAIL));
            Assert.That(whileFailed.SmokeTest?.Id, Is.EqualTo(failed.Id));
            Assert.That(StepAnswers.Of(blocked), Is.EqualTo("422 release-smoke-not-passed"), blocked.Content);
            Assert.That(StepAnswers.Of(unnamed), Is.EqualTo("409 check-changed"), unnamed.Content);
            Assert.That(StepAnswers.Of(stale), Is.EqualTo("409 check-changed"), stale.Content);
            Assert.That(
                history.Select(each => (each.Id, each.Result, each.Note)),
                Is.EqualTo(new (Guid, SmokeTestResult, string?)[]
                {
                    (passed.Id, SmokeTestResult.PASS, null),
                    (failed.Id, SmokeTestResult.FAIL, "Login page 500"),
                }),
                "newest first");
            Assert.That(current.SmokeTest?.Id, Is.EqualTo(passed.Id));
            Assert.That(closed.Status, Is.EqualTo(ReleaseStatus.CLOSED));
        });
    }

    [Test, Category("AC14"), Category("AC2"), Category("AC22"), Category("TP-047")]
    public async Task Should_ClaimServeAndRemoveASmokeTestsFiles_OnlyForThoseWhoMay()
    {
        var colleagueId = await Seed.TrackerMemberAsync(World.Company, "Cora Colleague", RoleIds.Member, [World.Project], Cancellation);
        var colleague = new StackActor(colleagueId, await IssuedSessionAsync(colleagueId, World.Company));
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await Tester(release).PassAsync(shop.Of(1, 2, 3, 4, 5, 8, 9, 10));
        await StepMarkAsync(release);
        var shot = await StepDraftAsync("shot.png", "image/png");
        var log = await StepDraftAsync("log.txt", "text/plain");
        var note = $"Login page 500 {MediaText.Reference(shot)} {MediaText.Reference(log)}";
        var steps = MemberSteps;

        var smoke = await steps.SmokeAsync(release, StepBodies.Smoke("FAIL", note), Cancellation);
        var whole = await steps.FileRawAsync(release, smoke.Id, shot, null, Cancellation);
        var part = await steps.FileRawAsync(release, smoke.Id, shot, "bytes=0-4", Cancellation);
        var otherRelease = await steps.FileRawAsync(shop.NextReleaseId, smoke.Id, shot, null, Cancellation);
        var otherCheck = await steps.FileRawAsync(release, Ids.NewId(), shot, null, Cancellation);
        var noGrant = await StepsAs(World.NoGrant).FileRawAsync(release, smoke.Id, shot, null, Cancellation);
        var foreign = await StepsAs(World.Outsider).FileRawAsync(release, smoke.Id, shot, null, Cancellation);
        var noGrantRemoval = await StepsAs(World.NoGrant).RemoveFileRawAsync(release, smoke.Id, shot, Cancellation);
        var foreignRemoval = await StepsAs(World.Outsider).RemoveFileRawAsync(release, smoke.Id, shot, Cancellation);
        var anonymous = await new StepClient(Api, string.Empty).FileRawAsync(release, smoke.Id, shot, null, Cancellation);
        var anonymousRemoval = await new StepClient(Api, string.Empty).RemoveFileRawAsync(release, smoke.Id, shot, Cancellation);
        var byColleague = await StepsAs(colleague).RemoveFileRawAsync(release, smoke.Id, shot, Cancellation);
        var byUploader = await steps.RemoveFileRawAsync(release, smoke.Id, shot, Cancellation);
        var byManager = await ManagerSteps.RemoveFileRawAsync(release, smoke.Id, log, Cancellation);
        var gone = await steps.FileRawAsync(release, smoke.Id, shot, null, Cancellation);
        var history = await steps.SmokeListAsync(release, Cancellation);

        Assert.That(history, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(smoke.Attachments.Select(file => file.Id), Is.EqualTo(new[] { shot, log }), "oldest upload first");
            Assert.That(smoke.Attachments.Select(file => file.Filename), Is.EqualTo(new[] { "shot.png", "log.txt" }));
            Assert.That(
                smoke.Attachments.Select(file => file.Url),
                Is.EqualTo(new[]
                {
                    $"/api/v1/releases/{release:D}/smoke-tests/{smoke.Id:D}/attachments/{shot:D}/content",
                    $"/api/v1/releases/{release:D}/smoke-tests/{smoke.Id:D}/attachments/{log:D}/content",
                }));
            Assert.That(whole.StatusCode, Is.EqualTo(HttpStatusCode.OK), whole.Content);
            Assert.That(whole.Content, Is.EqualTo("hello world"));
            Assert.That(part.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent), part.Content);
            Assert.That(part.Content, Is.EqualTo("hello"));
            Assert.That(
                new[] { otherRelease, otherCheck, noGrant, foreign, noGrantRemoval, foreignRemoval }.Select(StepAnswers.Of),
                Is.EqualTo(Enumerable.Repeat("404", 6)),
                "another release, another check, no grant, another company");
            Assert.That(
                new[] { anonymous, anonymousRemoval }.Select(StepAnswers.Of), Is.EqualTo(Enumerable.Repeat("401", 2)), "no session");
            Assert.That(byColleague.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byColleague.Content);
            Assert.That(byUploader.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), byUploader.Content);
            Assert.That(byManager.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), byManager.Content);
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), gone.Content);
            Assert.That(history[0].Attachments, Is.Empty);
            Assert.That(history[0].Note, Is.EqualTo(note), "the note stays");
        });
    }

    [Test, Category("AC15"), Category("AC12"), Category("TP-048")]
    public async Task Should_RefuseTheCloseForTheFirstThingMissing_AndNameEveryMustTestIssueNotPassed()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        var tester = Tester(release);
        await tester.PassAsync(shop.Of(1, 3, 8));
        await tester.FailAsync(shop[4], "Reset link is dead");
        await StepLetTimePassAsync();
        await StepMoveAsync(shop[4], IssueStatusRole.DONE);
        await tester.FailAsync(shop[2], "Receipt total is wrong");
        await tester.NotTestedAsync(shop[10], "No test account");
        await StepMustTestAsync(true, World.Member, shop.Of(2, 4, 7, 9, 10));
        var unpassed = shop.Of(2, 4, 5, 9, 10);
        var steps = MemberSteps;

        var beforeMark = await steps.CloseRawAsync(release, StepBodies.Step(unpassed), Cancellation);
        var marked = await StepMarkAsync(release, unpassed);
        var noSmoke = await steps.CloseRawAsync(release, StepBodies.Step(unpassed), Cancellation);
        var failedSmoke = await steps.SmokeAsync(release, StepBodies.Smoke("FAIL", "Login page 500"), Cancellation);
        var smokeFailed = await steps.CloseRawAsync(release, StepBodies.Step(unpassed), Cancellation);
        await steps.SmokeAsync(release, StepBodies.Smoke("PASS", replaces: failedSmoke.Id), Cancellation);
        var before = await Rows.SnapshotAsync(Cancellation);
        var mustTest = await steps.CloseRawAsync(release, StepBodies.Step(unpassed), Cancellation);
        var mustTestFirst = await steps.CloseRawAsync(release, StepBodies.Step([]), Cancellation);
        var after = await Rows.SnapshotAsync(Cancellation);
        await StepMustTestAsync(false, World.Manager, shop.Of(2, 4, 7, 9, 10));
        var closed = await StepCloseAsync(release, unpassed);

        var named = StepAnswers.Detail(mustTest);
        Assert.Multiple(() =>
        {
            Assert.That(StepAnswers.Of(beforeMark), Is.EqualTo("422 release-not-in-production"), beforeMark.Content);
            Assert.That(marked.Testing.MustTestBlocking, Is.EqualTo(unpassed), "a story blocks by its task");
            Assert.That(StepAnswers.Of(noSmoke), Is.EqualTo("422 release-smoke-not-passed"), noSmoke.Content);
            Assert.That(StepAnswers.Of(smokeFailed), Is.EqualTo("422 release-smoke-not-passed"), smokeFailed.Content);
            Assert.That(StepAnswers.Of(mustTest), Is.EqualTo("422 release-must-test-unpassed"), mustTest.Content);
            Assert.That(named, Does.Contain(shop[2]), "failed");
            Assert.That(named, Does.Contain(shop[4]), "ready to re-test");
            Assert.That(named, Does.Contain(shop[5]), "a story by its task");
            Assert.That(named, Does.Contain(shop[9]), "to test");
            Assert.That(named, Does.Contain(shop[10]), "not tested");
            Assert.That(
                StepAnswers.Of(mustTestFirst),
                Is.EqualTo("422 release-must-test-unpassed"),
                "must-test is judged before the list: " + mustTestFirst.Content);
            Assert.That(after, Is.EqualTo(before), "nothing closed, moved or recorded");
            Assert.That(closed.Status, Is.EqualTo(ReleaseStatus.CLOSED), "unmarked by a person, it closes");
        });
    }

    [Test, Category("AC16"), Category("TP-049")]
    public async Task Should_RefuseAsChanged_When_AVerdictChangesTheListAfterTheDialogReadIt()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        var tester = Tester(release);
        await tester.PassAsync(shop.Of(1, 2, 3, 4, 5, 8, 10));
        await StepMarkAsync(release, shop.Of(9));
        await StepSmokeAsync(release);
        var steps = MemberSteps;

        await tester.PassAsync(shop[9]);
        var afterPass = await Rows.SnapshotAsync(Cancellation);
        var passedSince = await steps.CloseRawAsync(release, StepBodies.Step(shop.Of(9)), Cancellation);
        var stillAfterPass = await Rows.SnapshotAsync(Cancellation);
        await tester.ClearAsync(shop[1]);
        var afterClear = await Rows.SnapshotAsync(Cancellation);
        var clearedSince = await steps.CloseRawAsync(release, StepBodies.Step([]), Cancellation);
        var stillAfterClear = await Rows.SnapshotAsync(Cancellation);
        var records = await StepRecordsAsync("release.closed");
        var closed = await StepCloseAsync(release, shop.Of(1));

        Assert.Multiple(() =>
        {
            Assert.That(StepAnswers.Of(passedSince), Is.EqualTo("409 release-changed"), passedSince.Content);
            Assert.That(stillAfterPass, Is.EqualTo(afterPass), "nothing closed, moved or recorded");
            Assert.That(StepAnswers.Of(clearedSince), Is.EqualTo("409 release-changed"), clearedSince.Content);
            Assert.That(stillAfterClear, Is.EqualTo(afterClear));
            Assert.That(records, Is.Empty, "no close in the audit trail");
            Assert.That(closed.Status, Is.EqualTo(ReleaseStatus.CLOSED), "with the list as it now is");
        });
    }

    [Test, Category("AC17"), Category("TP-050")]
    public async Task Should_CarryWhatFailsToTheNextReleaseAndLeaveTheRest_When_Closing()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await StepStatesAsync(shop);
        await Tester(release).PassAsync(shop[10]);
        await StepMarkAsync(release, shop.Of(2, 4, 5, 9));
        await StepSmokeAsync(release);

        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var story = await FileAsync("Story", "Web: order history", Accounts, Customers);
        var oneTask = await FileAsync("Sub-task", "Web: history query", parentKey: story);
        var otherTask = await FileAsync("Sub-task", "Web: history export", parentKey: story);
        var stays = await FileAsync("Task", "Web: history list", Accounts, Customers);
        foreach (var key in new[] { story, oneTask, otherTask, stays })
        {
            await InAsync(key, frontend);
            await DoneAsync(key);
        }

        var web = await CutAsync(frontend.Release);
        var areas = new AreaClient(Api, World.Member.Token);
        var split = await areas.MovePartAsync(frontend.Release, story, 2, Cancellation);
        var webTester = Tester(frontend.Release);
        await webTester.PassAsync(stays);
        await webTester.FailAsync(story, "History is empty");
        await StepMarkAsync(frontend.Release, story);
        await StepSmokeAsync(frontend.Release);

        var closed = await StepCloseAsync(release, shop.Of(2, 4, 5, 9));
        var webClosed = await StepCloseAsync(frontend.Release, story);
        var placements = await StepPlacementsAsync(shop.Of(1, 2, 3, 4, 5, 8, 9, 10));
        var statuses = new[]
        {
            (await Api.Issues(World.Member.Token).GetAsync(shop[2], Cancellation)).Status.Name,
            (await Api.Issues(World.Member.Token).GetAsync(shop[4], Cancellation)).Status.Name,
        };
        var moved = await StepPlacementsAsync(story, oneTask, otherTask);
        var parts = await Rows.PartsAsync([story, oneTask, otherTask], Cancellation);

        Assert.That(Row(split, story).Part, Is.EqualTo(2), "the story was in part 2 before the close");
        var next = (Guid?)shop.NextReleaseId;
        var stayed = (ReleaseId: (Guid?)release, Included: true);
        var webNext = (Guid?)web.Next.Id;
        Assert.Multiple(() =>
        {
            Assert.That(Keys(closed), Is.EqualTo(shop.Of(1, 5, 3, 9, 10, 8)), "what failed has left; the rest by audience, area, part and number");
            Assert.That(
                new[] { closed.Testing.Passed, closed.Testing.Failed, closed.Testing.Retest, closed.Testing.NotTested, closed.Testing.ToTest },
                Is.EqualTo(new[] { 4, 0, 0, 1, 1 }),
                "passed, failed, re-test, not tested, to test");
            Assert.That(
                closed.Carried.Select(each => (each.Key, each.ReleaseId, each.Version, each.Verdict.Result, each.Verdict.Note)),
                Is.EquivalentTo(new (string, Guid, string, TestVerdictResult, string?)[]
                {
                    (shop[2], shop.NextReleaseId, "2.5.0", TestVerdictResult.FAIL, "Receipt total is wrong"),
                    (shop[4], shop.NextReleaseId, "2.5.0", TestVerdictResult.FAIL, "Reset link is dead"),
                }),
                "with the verdict they left with");
            Assert.That(
                placements,
                Is.EqualTo(new[]
                {
                    stayed, (next, false), stayed, (next, true), stayed, stayed, stayed, stayed,
                }),
                "a failed issue targets the next release, one done again is in it, the rest stay");
            Assert.That(statuses, Is.EqualTo(new[] { "Working", "Done" }));
            Assert.That(moved, Is.EqualTo(new[] { (webNext, false), (webNext, true), (webNext, true) }), "a story with its tasks");
            Assert.That(parts, Is.EqualTo(Enumerable.Repeat("- -", 3)), "no part is taken along");
            Assert.That(webClosed.Carried.Select(each => each.Key), Is.EqualTo(new[] { story }));
            Assert.That(
                webClosed.ReleaseAreas.Where(area => area.AreaId == Accounts).Select(area => area.Part),
                Is.EqualTo(new[] { 1 }),
                "part 2 holds nothing now");
        });
    }

    [Test, Category("AC17"), Category("TP-051")]
    public async Task Should_ReadToTestAgainAndBeListedOnBothReleases_When_ACarriedIssueFailsAndIsCarriedAgain()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        var next = shop.NextReleaseId;
        await StepStatesAsync(shop);
        await Tester(release).PassAsync(shop[10]);
        await StepMarkAsync(release, shop.Of(2, 4, 5, 9));
        await StepSmokeAsync(release);
        await StepCloseAsync(release, shop.Of(2, 4, 5, 9));
        await StepLetTimePassAsync();
        await StepMoveAsync(shop[2], IssueStatusRole.DONE);

        var cut = await CutAsync(next);
        var again = await ContentsAsync(next);
        await Tester(next).FailAsync(shop[2], "Still wrong");
        await StepMarkAsync(next, shop.Of(2, 4));
        await StepSmokeAsync(next);
        await StepCloseAsync(next, shop.Of(2, 4));
        var first = await ContentsAsync(release);
        var second = await ContentsAsync(next);
        var issue = await Api.Issues(World.Member.Token).GetAsync(shop[2], Cancellation);
        var placements = await StepPlacementsAsync(shop.Of(2, 4));

        var third = cut.Next.Id;
        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { Row(again, shop[2]).TestState, Row(again, shop[4]).TestState },
                Is.All.EqualTo(IssueTestState.TO_TEST));
            Assert.That(Row(again, shop[2]).Verdict, Is.Null, "no verdict in its new release");
            Assert.That(Row(again, shop[4]).Verdict, Is.Null);
            Assert.That(
                first.Carried.Select(each => (each.Key, each.ReleaseId, each.Version, each.Verdict.Note)),
                Is.EquivalentTo(new (string, Guid, string, string?)[]
                {
                    (shop[2], third, "2.6.0", "Receipt total is wrong"),
                    (shop[4], next, "2.5.0", "Reset link is dead"),
                }));
            Assert.That(
                second.Carried.Select(each => (each.Key, each.ReleaseId, each.Version, each.Verdict.Note)),
                Is.EqualTo(new (string, Guid, string, string?)[] { (shop[2], third, "2.6.0", "Still wrong") }));
            Assert.That(issue.Verdicts.Select(verdict => verdict.Version), Is.EqualTo(new[] { "2.5.0", "2.4.0" }), "newest first");
            Assert.That(issue.Status.Name, Is.EqualTo("Working"));
            Assert.That(placements, Is.EqualTo(new[] { ((Guid?)third, false), ((Guid?)next, true) }));
        });
    }

    [Test, Category("AC18"), Category("TP-052")]
    public async Task Should_RefuseEveryWriteAndStillRead_When_TheReleaseIsClosed()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        var tester = Tester(release);
        var shot = await StepDraftAsync("shot.png", "image/png");
        await tester.FailAsync(shop[2], $"Receipt total is wrong {MediaText.Reference(shot)}");
        await tester.PassAsync(shop.Of(1, 3, 4, 5, 8, 9, 10));
        await StepMarkAsync(release, shop.Of(2));
        var log = await StepDraftAsync("log.txt", "text/plain");
        var steps = MemberSteps;
        var smoke = await steps.SmokeAsync(release, StepBodies.Smoke("PASS", MediaText.Reference(log)), Cancellation);
        await StepCloseAsync(release, shop.Of(2));
        var verdicts = StepVerdictsAs(World.Member);
        var areas = new AreaClient(Api, World.Member.Token);
        var files = Api.IssueFiles(World.Member.Token);
        var current = await tester.CurrentAsync(shop[1]);

        var before = await Rows.SnapshotAsync(Cancellation);
        var recorded = await verdicts.RecordRawAsync(release, shop[1], StepBodies.Passed("SCREEN", current), Cancellation);
        var cleared = await verdicts.ClearRawAsync(release, shop[1], current, Cancellation);
        var everyStep = await StepEveryStepAsync(steps, release);
        var owned = await areas.SetAreaRawAsync(
            release, AreaBodies.Area(Accounts, 1, World.Member.Id, null), Cancellation);
        var started = await areas.SetAreaRawAsync(
            release, AreaBodies.Area(Accounts, 1, null, null).With("started", true), Cancellation);
        var moved = await areas.MovePartRawAsync(release, shop[1], 2, Cancellation);
        var verdictFile = await files.RemoveRawAsync(shop[2], shot, Cancellation);
        var smokeFile = await steps.RemoveFileRawAsync(release, smoke.Id, log, Cancellation);
        var after = await Rows.SnapshotAsync(Cancellation);
        var read = await ContentsAsync(release);
        var history = await verdicts.HistoryAsync(release, shop[2], Cancellation);
        var smokes = await steps.SmokeListAsync(release, Cancellation);
        var verdictBytes = await files.ContentRawAsync(shop[2], shot, null, Cancellation);
        var smokeBytes = await steps.FileRawAsync(release, smoke.Id, log, null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { recorded, cleared, owned, started, moved, verdictFile, smokeFile }.Select(StepAnswers.Of),
                Is.EqualTo(Enumerable.Repeat("422 release-frozen", 7)),
                "verdict, clear, owner, start, part, the verdict's file, the smoke test's file");
            Assert.That(everyStep, Is.EqualTo(Enumerable.Repeat("422 release-frozen", 4)), "mark, undo, smoke, close");
            Assert.That(after, Is.EqualTo(before));
            Assert.That(read.Status, Is.EqualTo(ReleaseStatus.CLOSED));
            Assert.That(history.Select(verdict => verdict.Result), Is.EqualTo(new[] { TestVerdictResult.FAIL }));
            Assert.That(smokes.Select(each => each.Id), Is.EqualTo(new[] { smoke.Id }));
            Assert.That(verdictBytes.Content, Is.EqualTo("hello world"), $"{verdictBytes.StatusCode}");
            Assert.That(smokeBytes.Content, Is.EqualTo("hello world"), $"{smokeBytes.StatusCode}");
        });
    }

    [Test, Category("AC4"), Category("TP-053")]
    public async Task Should_RefuseEveryStepToAssistantsAndCi_And_AllowItToAMembersSession()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await Tester(release).PassAsync(shop.Of(1, 2, 3, 4, 5, 8, 9, 10));
        var steps = MemberSteps;

        var beforeMark = await Rows.SnapshotAsync(Cancellation);
        var marks = await StepByTokensAsync(each => each.MarkRawAsync(release, StepBodies.Step([]), Cancellation));
        var afterMarks = await Rows.SnapshotAsync(Cancellation);
        await StepMarkAsync(release);
        var beforeSmoke = await Rows.SnapshotAsync(Cancellation);
        var smokes = await StepByTokensAsync(each => each.SmokeRawAsync(release, StepBodies.Smoke("PASS"), Cancellation));
        var afterSmokes = await Rows.SnapshotAsync(Cancellation);
        await StepSmokeAsync(release);
        var beforeClose = await Rows.SnapshotAsync(Cancellation);
        var undos = await StepByTokensAsync(each => each.UnmarkRawAsync(release, Cancellation));
        var closes = await StepByTokensAsync(each => each.CloseRawAsync(release, StepBodies.Step([]), Cancellation));
        var afterCloses = await Rows.SnapshotAsync(Cancellation);
        var assistantReads = await StepsAs(World.MemberAssistant).SmokeListAsync(release, Cancellation);
        var undone = await steps.UnmarkAsync(release, Cancellation);
        await StepLetTimePassAsync();
        var marked = await StepMarkAsync(release);
        await StepSmokeAsync(release);
        var closed = await StepCloseAsync(release);

        var refused = Enumerable.Repeat("403 person-required", 3).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(marks, Is.EqualTo(refused), "mark: the Manager's assistant, the Member's, CI");
            Assert.That(smokes, Is.EqualTo(refused), "smoke test");
            Assert.That(undos, Is.EqualTo(refused), "undo");
            Assert.That(closes, Is.EqualTo(refused), "close");
            Assert.That(afterMarks, Is.EqualTo(beforeMark));
            Assert.That(afterSmokes, Is.EqualTo(beforeSmoke));
            Assert.That(afterCloses, Is.EqualTo(beforeClose));
            Assert.That(assistantReads, Has.Count.EqualTo(1), "an assistant reads");
            Assert.That(undone.ProductionAt, Is.Null);
            Assert.That(marked.ProductionBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(closed.Status, Is.EqualTo(ReleaseStatus.CLOSED));
        });
    }

    [Test, Category("AC22"), Category("TP-054")]
    public async Task Should_AnswerNotFound_When_AStepNamesAReleaseTheCallerMayNotSee()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await Tester(release).PassAsync(shop.Of(1, 2, 3, 4, 5, 8, 9, 10));
        var steps = MemberSteps;
        var otherProject = StepBodies.Step([], also: [(World.OtherMainRelease, [])]);
        var otherCompany = StepBodies.Step([], also: [(World.UmbraMainRelease, [])]);

        var beforeMark = await Rows.SnapshotAsync(Cancellation);
        var markOtherProject = await steps.MarkRawAsync(release, otherProject, Cancellation);
        var markOtherCompany = await steps.MarkRawAsync(release, otherCompany, Cancellation);
        var afterMark = await Rows.SnapshotAsync(Cancellation);
        await StepMarkAsync(release);
        await StepSmokeAsync(release);
        var before = await Rows.SnapshotAsync(Cancellation);
        var noGrant = await StepEveryStepAsync(StepsAs(World.NoGrant), release);
        var noGrantList = await StepsAs(World.NoGrant).SmokeListRawAsync(release, Cancellation);
        var outsider = await StepEveryStepAsync(StepsAs(World.Outsider), release);
        var outsiderList = await StepsAs(World.Outsider).SmokeListRawAsync(release, Cancellation);
        var anonymous = await StepEveryStepAsync(new StepClient(Api, string.Empty), release);
        var anonymousList = await new StepClient(Api, string.Empty).SmokeListRawAsync(release, Cancellation);
        var closeOtherProject = await steps.CloseRawAsync(release, otherProject, Cancellation);
        var closeOtherCompany = await steps.CloseRawAsync(release, otherCompany, Cancellation);
        var after = await Rows.SnapshotAsync(Cancellation);

        var notFound = Enumerable.Repeat("404", 4).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { markOtherProject, markOtherCompany, closeOtherProject, closeOtherCompany }.Select(StepAnswers.Of),
                Is.EqualTo(notFound),
                "`also` naming another project's release, another company's");
            Assert.That(afterMark, Is.EqualTo(beforeMark));
            Assert.That(noGrant, Is.EqualTo(notFound), "no grant: mark, undo, smoke, close");
            Assert.That(outsider, Is.EqualTo(notFound), "another company");
            Assert.That(StepAnswers.Of(noGrantList), Is.EqualTo("404"), noGrantList.Content);
            Assert.That(StepAnswers.Of(outsiderList), Is.EqualTo("404"), outsiderList.Content);
            Assert.That(anonymous, Is.EqualTo(Enumerable.Repeat("401", 4)), "no session");
            Assert.That(StepAnswers.Of(anonymousList), Is.EqualTo("401"), anonymousList.Content);
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC23"), Category("TP-055")]
    public async Task Should_RecordTheCarryOverInTheIssuesHistoryAndEachStepInTheAuditTrail()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        var tester = Tester(release);
        await tester.FailAsync(shop[2], "Receipt total is wrong");
        await tester.PassAsync(shop.Of(1, 3, 4, 5, 8, 9, 10));
        var steps = MemberSteps;

        var early = await steps.CloseRawAsync(release, StepBodies.Step(shop.Of(2)), Cancellation);
        var refusedRecords = await StepRecordsAsync("release.closed");
        await StepMarkAsync(release, shop.Of(2));
        await ManagerSteps.UnmarkAsync(release, Cancellation);
        await StepLetTimePassAsync();
        await StepMarkAsync(release, shop.Of(2));
        await StepSmokeAsync(release);
        await StepCloseAsync(release, shop.Of(2));
        var marks = await StepRecordsAsync("release.marked_in_production");
        var undos = await StepRecordsAsync("release.production_unmarked");
        var smokes = await StepRecordsAsync("release.smoke_test_recorded");
        var closes = await StepRecordsAsync("release.closed");
        var carried = await StepHistoryAsync(shop[2], "issue.carried_over");
        var kept = await StepHistoryAsync(shop[1], "issue.carried_over");

        var records = marks.Concat(undos).Concat(smokes).Concat(closes).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(StepAnswers.Of(early), Is.EqualTo("422 release-not-in-production"), early.Content);
            Assert.That(refusedRecords, Is.Empty, "a refused step records nothing");
            Assert.That(marks.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id, World.Member.Id }));
            Assert.That(undos.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Manager.Id }));
            Assert.That(smokes.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id }));
            Assert.That(closes.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id }));
            Assert.That(records.Select(row => row.ActorTokenId), Is.All.Null);
            Assert.That(records.Select(row => row.ProjectId), Is.All.EqualTo(World.Project));
            Assert.That(records.Select(row => row.TargetIds.Contains(release)), Is.All.True, "each names the release");
            Assert.That(carried.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id }));
            Assert.That(carried.Select(row => row.ActorTokenId), Is.All.Null);
            Assert.That(kept, Is.Empty, "an issue that stayed was not carried");
        });
    }

    [Test, Category("AC20"), Category("TP-056")]
    public async Task Should_ShowWhoMarkedAndWhoClosedOnTheReleaseList()
    {
        var shop = await StepShopAsync();
        var release = shop.Backend.Release;
        await StepPlainAsync(shop);
        var releases = Api.Releases(World.Member.Token);

        await StepMarkAsync(release, shop.Of(2, 9, 10));
        var markedRow = (await releases.ListAsync(World.Project, Cancellation)).Single(each => each.Id == release);
        var marked = await releases.GetAsync(release, Cancellation);
        await MemberSteps.UnmarkAsync(release, Cancellation);
        var undoneRow = (await releases.ListAsync(World.Project, Cancellation)).Single(each => each.Id == release);
        var undone = await releases.GetAsync(release, Cancellation);
        await StepLetTimePassAsync();
        await StepMarkAsync(release, shop.Of(2, 9, 10));
        await StepSmokeAsync(release);
        await StepCloseAsync(release, shop.Of(2, 9, 10));
        var closedRow = (await releases.ListAsync(World.Project, Cancellation)).Single(each => each.Id == release);
        var closed = await releases.GetAsync(release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(markedRow.ProductionAt, Is.EqualTo(TargetNow));
            Assert.That(markedRow.ProductionBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(marked.ProductionAt, Is.EqualTo(TargetNow));
            Assert.That(marked.ProductionBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(marked.Status, Is.EqualTo(ReleaseStatus.CUT));
            Assert.That(undoneRow.ProductionAt, Is.Null);
            Assert.That(undoneRow.ProductionBy, Is.Null);
            Assert.That(undone.ProductionAt, Is.Null);
            Assert.That(undone.ProductionBy, Is.Null);
            Assert.That(closedRow.Status, Is.EqualTo(ReleaseStatus.CLOSED));
            Assert.That(closedRow.ClosedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(closedRow.ProductionBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(closed.ClosedAt, Is.EqualTo(TargetNow));
            Assert.That(closed.ClosedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(
                new[] { closedRow.Testing?.Passed, closedRow.Testing?.Failed, closedRow.Testing?.ToTest },
                Is.EqualTo(new int?[] { 5, 0, 2 }),
                "passed, failed, to test: the carried issue has left");
        });
    }

    [Test, Category("AC18"), Category("TP-057")]
    public async Task Should_LandBeforeTheCloseOrBeRefused_When_AVerdictRacesIt()
    {
        var shop = await StepShopAsync();
        var web = await StepWebShopAsync();
        var closeFirst = shop.Backend.Release;
        var verdictFirst = web.Frontend.Release;
        await Tester(closeFirst).PassAsync(shop.Of(1, 2, 3, 4, 5, 8, 10));
        await StepMarkAsync(closeFirst, shop.Of(9));
        await StepSmokeAsync(closeFirst);
        await Tester(verdictFirst).PassAsync(web.Eleven);
        await StepMarkAsync(verdictFirst, web.Twelve);
        await StepSmokeAsync(verdictFirst);
        var steps = MemberSteps;
        var verdicts = StepVerdictsAs(World.Member);

        await using var firstHold = await HoldTheReleaseAsync(closeFirst);
        var closing = steps.CloseRawAsync(closeFirst, StepBodies.Step(shop.Of(9)), Cancellation);
        await firstHold.AwaitWaitersAsync(1, closing, Cancellation);
        var late = verdicts.RecordRawAsync(closeFirst, shop[9], StepBodies.Passed("SCREEN", null), Cancellation);
        await firstHold.AwaitWaitersAsync(2, late, Cancellation);
        await firstHold.CommitAsync(Cancellation);
        var won = await closing;
        var refused = await late;

        await using var secondHold = await HoldTheReleaseAsync(verdictFirst);
        var recording = verdicts.RecordRawAsync(verdictFirst, web.Twelve, StepBodies.Passed("SCREEN", null), Cancellation);
        await secondHold.AwaitWaitersAsync(1, recording, Cancellation);
        var overtaken = steps.CloseRawAsync(verdictFirst, StepBodies.Step([web.Twelve]), Cancellation);
        await secondHold.AwaitWaitersAsync(2, overtaken, Cancellation);
        await secondHold.CommitAsync(Cancellation);
        var landed = await recording;
        var changed = await overtaken;

        var shut = await ContentsAsync(closeFirst);
        var shutHistory = await verdicts.HistoryAsync(closeFirst, shop[9], Cancellation);
        var stillCut = await ContentsAsync(verdictFirst);
        Assert.Multiple(() =>
        {
            Assert.That(StepAnswers.Of(won), Is.EqualTo("200"), won.Content);
            Assert.That(StepAnswers.Of(refused), Is.EqualTo("422 release-frozen"), refused.Content);
            Assert.That(shut.Status, Is.EqualTo(ReleaseStatus.CLOSED));
            Assert.That(Row(shut, shop[9]).TestState, Is.EqualTo(IssueTestState.TO_TEST));
            Assert.That(shutHistory, Is.Empty, "a closed release never gains a check");
            Assert.That(StepAnswers.Of(landed), Is.EqualTo("200"), landed.Content);
            Assert.That(StepAnswers.Of(changed), Is.EqualTo("409 release-changed"), changed.Content);
            Assert.That(stillCut.Status, Is.EqualTo(ReleaseStatus.CUT));
            Assert.That(Row(stillCut, web.Twelve).TestState, Is.EqualTo(IssueTestState.PASSED));
        });
    }
}
