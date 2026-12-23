using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Acceptance.Findings;
using Tcms.IntegrationTests.Acceptance.PullRequests;
using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// Needs you (spec 049 <c>## What waits on whom</c>) for the items testing a release and marking work leave behind: failed and ready to
/// re-test issues, unowned parts, releases that cannot close and blocked issues, with the rules of the whole list.
/// </summary>
[TestFixture]
public sealed class NeedsYouReleaseTests : ReleaseNeedsTest
{
    [Test, Category("AC3"), Category("TP-010")]
    public async Task Should_ListAFailedIssueAsYoursToItsAssigneeAndOpenWhenUnassigned_When_ItsNewestVerdictFails()
    {
        var keys = await ReleaseCutAsync("Import supplier invoices", "Export to accounting", "Refund search", "Refund filters");
        await ReleaseAssignAsync(keys[0], Nora.Id);
        await ReleaseFailAsync(keys[0]);
        await ReleaseFailAsync(keys[1]);
        await ReleasePassAsync(keys[2]);
        await ReleaseFailAsync(keys[3]);
        await MemberVerdicts.ClearAsync(Release, keys[3], (await VerdictHistoryAsync(keys[3]))[0].Id, Cancellation);
        await ReleaseJudgedAtAsync(keys[0], TargetNow.AddMinutes(-5));

        var nora = await ReleaseReadAsync(Nora);
        var milo = await ReleaseReadAsync(World.Member);

        var mine = nora.Of(NeedsYouKind.VERDICT_FAILED);
        Assert.Multiple(() =>
        {
            Assert.That(
                mine.Select(item => (item.Owner, item.IssueKey, item.Title, item.ReleaseId)),
                Is.EquivalentTo(new[]
                {
                    (NeedsYouOwner.YOU, (string?)keys[0], "Import supplier invoices", (Guid?)Release),
                    (NeedsYouOwner.ANYONE, keys[1], "Export to accounting", Release),
                }),
                "Nora's failed issues");
            Assert.That(
                mine.Where(item => item.IssueKey == keys[0]).Select(item => item.Since),
                Is.EqualTo(new[] { TargetNow.AddMinutes(-5) }),
                "since the verdict");
            Assert.That(
                milo.Of(NeedsYouKind.VERDICT_FAILED).Select(item => (item.Owner, item.IssueKey)),
                Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, (string?)keys[1]) }),
                "Milo's failed issues");
        });
    }

    [Test, Category("AC3"), Category("AC12"), Category("TP-010")]
    public async Task Should_DropTheFailedIssue_When_ItPasses()
    {
        var keys = await ReleaseCutAsync("Import supplier invoices");
        await ReleaseFailAsync(keys[0]);
        var before = await ReleaseReadAsync(Nora);

        await ReleasePassAsync(keys[0]);
        var after = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(before.Of(NeedsYouKind.VERDICT_FAILED).Select(item => item.IssueKey), Is.EqualTo(new[] { keys[0] }), "failed");
            Assert.That(after.Of(NeedsYouKind.VERDICT_FAILED), Is.Empty, "passed");
        });
    }

    [Test, Category("AC3"), Category("AC12"), Category("TP-010")]
    public async Task Should_DropTheFailedIssue_When_ItsReleaseCloses()
    {
        var keys = await ReleaseCutAsync("Import supplier invoices");
        await ReleaseFailAsync(keys[0]);
        var before = await ReleaseReadAsync(Nora);

        await ReleaseShipAsync(Release, keys[0]);
        await ReleaseSmokeAsync(Release);
        await ReleaseCloseAsync(Release, keys[0]);
        var after = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(before.Of(NeedsYouKind.VERDICT_FAILED).Select(item => item.IssueKey), Is.EqualTo(new[] { keys[0] }), "cut");
            Assert.That(after.Of(NeedsYouKind.VERDICT_FAILED), Is.Empty, "closed");
        });
    }

    [Test, Category("AC3"), Category("TP-011")]
    public async Task Should_ListAReadyToRetestIssueToItsPartOwner_When_ItIsDoneAgainAfterTheFailure()
    {
        var moved = await VerdictDoneAsync("Import supplier invoices", Payments);
        var unmoved = await VerdictDoneAsync("Export to accounting", Checkout);
        await CutAsync(Release);
        await ReleaseAssignAsync(moved, World.Member.Id);
        await ReleaseOwnAsync(Payments, Nora.Id);
        await VerdictMoveAsync(unmoved, IssueStatusRole.WORKING);
        await ReleaseFailAsync(moved);
        await ReleaseFailAsync(unmoved);
        await VerdictLetTimePassAsync();
        await VerdictMoveAsync(moved, IssueStatusRole.DONE);
        await VerdictMoveAsync(unmoved, IssueStatusRole.DONE);

        var nora = await ReleaseReadAsync(Nora);
        var milo = await ReleaseReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Of(NeedsYouKind.RETEST).Select(item => (item.Owner, item.IssueKey, item.Title, item.ReleaseId)),
                Is.EquivalentTo(new[]
                {
                    (NeedsYouOwner.YOU, (string?)moved, "Import supplier invoices", (Guid?)Release),
                    (NeedsYouOwner.ANYONE, unmoved, "Export to accounting", Release),
                }),
                "Nora's re-tests");
            Assert.That(nora.Of(NeedsYouKind.RETEST).Where(item => item.Since == default), Is.Empty, "each has a since");
            Assert.That(
                milo.Of(NeedsYouKind.RETEST).Select(item => (item.Owner, item.IssueKey)),
                Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, (string?)unmoved) }),
                "Milo, the assignee of Nora's part, reads only the unowned one");
            Assert.That(nora.Of(NeedsYouKind.VERDICT_FAILED), Is.Empty, "no longer reads failed");
        });
    }

    [Test, Category("AC3"), Category("AC12"), Category("TP-011")]
    public async Task Should_DropTheReadyToRetestIssue_When_ItPasses()
    {
        var keys = await ReleaseCutAsync("Import supplier invoices");
        await ReleaseFailAsync(keys[0]);
        await VerdictLetTimePassAsync();
        await VerdictMoveAsync(keys[0], IssueStatusRole.DONE);
        var before = await ReleaseReadAsync(Nora);

        await ReleasePassAsync(keys[0]);
        var after = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(before.Of(NeedsYouKind.RETEST).Select(item => item.IssueKey), Is.EqualTo(new[] { keys[0] }), "to re-test");
            Assert.That(after.Of(NeedsYouKind.RETEST), Is.Empty, "passed");
        });
    }

    [Test, Category("AC3"), Category("TP-036")]
    public async Task Should_AgreeWithTheReleasePage_When_IssuesReadFailedAndReadyToRetest()
    {
        var keys = await ReleaseCutAsync("Moved back", "Fixed again", "Never moved", "Never moved, then done");
        await VerdictMoveAsync(keys[2], IssueStatusRole.WORKING);
        await VerdictMoveAsync(keys[3], IssueStatusRole.WORKING);
        await ReleaseFailAsync(keys[0]);
        await ReleaseFailAsync(keys[1]);
        await ReleaseFailAsync(keys[2]);
        await ReleaseFailAsync(keys[3]);
        await VerdictLetTimePassAsync();
        await VerdictMoveAsync(keys[1], IssueStatusRole.DONE);
        await VerdictMoveAsync(keys[3], IssueStatusRole.DONE);

        var home = await ReleaseReadAsync(Nora);
        var page = await ContentsAsync(Release);

        var failed = new[] { keys[0], keys[2] };
        var retest = new[] { keys[1], keys[3] };
        Assert.Multiple(() =>
        {
            Assert.That(home.Of(NeedsYouKind.VERDICT_FAILED).Select(item => item.IssueKey), Is.EquivalentTo(failed), "Home, failed");
            Assert.That(
                page.Issues.Where(issue => issue.TestState == IssueTestState.FAILED).Select(issue => issue.Key),
                Is.EquivalentTo(failed),
                "release page, failed");
            Assert.That(home.Of(NeedsYouKind.RETEST).Select(item => item.IssueKey), Is.EquivalentTo(retest), "Home, re-test");
            Assert.That(
                page.Issues.Where(issue => issue.TestState == IssueTestState.RETEST).Select(issue => issue.Key),
                Is.EquivalentTo(retest),
                "release page, re-test");
        });
    }

    [Test, Category("AC6"), Category("AC12"), Category("TP-016")]
    public async Task Should_ListAnUnownedPartOfACutReleaseToEveryReader_When_ItHasIssuesToTest()
    {
        await VerdictDoneAsync("Import supplier invoices", Payments);
        await VerdictDoneAsync("Export to accounting", Checkout);
        await ReleaseStackAsync("Web", "2.5.0", "Not cut yet");
        await CutAsync(Release);
        await ReleaseOwnAsync(Payments, World.Manager.Id);

        var nora = await ReleaseReadAsync(Nora);
        var milo = await ReleaseReadAsync(World.Member);
        await ReleaseOwnAsync(Checkout, World.Manager.Id);
        var owned = await ReleaseReadAsync(Nora);

        var expected = new[] { (NeedsYouOwner.ANYONE, (Guid?)Release) };
        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Of(NeedsYouKind.AREA_UNOWNED).Select(item => (item.Owner, item.ReleaseId)), Is.EqualTo(expected), "Nora");
            Assert.That(
                milo.Of(NeedsYouKind.AREA_UNOWNED).Select(item => (item.Owner, item.ReleaseId)), Is.EqualTo(expected), "Milo");
            Assert.That(nora.Of(NeedsYouKind.AREA_UNOWNED).Where(item => item.Since == default), Is.Empty, "it has a since");
            Assert.That(owned.Of(NeedsYouKind.AREA_UNOWNED), Is.Empty, "once the part has an owner");
        });
    }

    [Test, Category("AC6"), Category("AC12"), Category("TP-017")]
    public async Task Should_ListAReleaseInProductionThatCannotCloseToAnyone_When_SmokeOrAMustTestIsNotPassed()
    {
        var unsmoked = (await ReleaseCutAsync("No smoke test yet"))[0];
        var web = await ReleaseStackAsync("Web", "1.4.0", "Must hold");
        var mobile = await ReleaseStackAsync("Mobile", "3.0.0", "Not in production");
        var desk = await ReleaseStackAsync("Desk", "5.0.0", "Nothing blocks");
        await Api.Issues(World.Manager.Token).UpdateAsync(web.Key, VerdictBodies.MustTest(true), Cancellation);
        await CutAsync(web.Stack.Release);
        await CutAsync(mobile.Stack.Release);
        await CutAsync(desk.Stack.Release);
        await ReleaseShipAsync(Release, unsmoked);
        await ReleaseShipAsync(web.Stack.Release, web.Key);
        await ReleaseSmokeAsync(web.Stack.Release);
        await ReleaseShipAsync(desk.Stack.Release, desk.Key);
        await ReleaseSmokeAsync(desk.Stack.Release);

        var blocked = await ReleaseReadAsync(Nora);
        await ReleaseSmokeAsync(Release);
        await MemberVerdicts.RecordAsync(web.Stack.Release, web.Key, VerdictBodies.Passed(), Cancellation);
        await ReleaseCloseAsync(desk.Stack.Release, desk.Key);
        var free = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(
                blocked.Of(NeedsYouKind.CLOSE_BLOCKED).Select(item => (item.Owner, item.ReleaseId)),
                Is.EquivalentTo(new[]
                {
                    (NeedsYouOwner.ANYONE, (Guid?)Release),
                    (NeedsYouOwner.ANYONE, web.Stack.Release),
                }),
                "blocked");
            Assert.That(blocked.Of(NeedsYouKind.CLOSE_BLOCKED).Where(item => item.Since == default), Is.Empty, "each has a since");
            Assert.That(free.Of(NeedsYouKind.CLOSE_BLOCKED), Is.Empty, "once nothing blocks, and a closed release");
        });
    }

    [Test, Category("AC6"), Category("TP-038")]
    public async Task Should_ListCloseBlockedExactlyWhileTheReleaseRefusesToClose_When_SmokeThenMustTestIsMissing()
    {
        var key = (await ReleaseCutAsync("Must hold"))[0];
        await Api.Issues(World.Manager.Token).UpdateAsync(key, VerdictBodies.MustTest(true), Cancellation);
        await ReleaseShipAsync(Release, key);
        var steps = new StepClient(Api, World.Manager.Token);

        var noSmoke = await ReleaseReadAsync(Nora);
        var noSmokeClose = await steps.CloseRawAsync(Release, StepBodies.Step([key]), Cancellation);
        await ReleaseSmokeAsync(Release);
        var mustTest = await ReleaseReadAsync(Nora);
        var mustTestClose = await steps.CloseRawAsync(Release, StepBodies.Step([key]), Cancellation);
        await ReleasePassAsync(key);
        var clear = await ReleaseReadAsync(Nora);
        var clearClose = await steps.CloseRawAsync(Release, StepBodies.Step([]), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(noSmoke.Of(NeedsYouKind.CLOSE_BLOCKED).Select(item => item.ReleaseId), Is.EqualTo(new Guid?[] { Release }));
            Assert.That(StepAnswers.Of(noSmokeClose), Is.EqualTo("422 release-smoke-not-passed"), noSmokeClose.Content);
            Assert.That(mustTest.Of(NeedsYouKind.CLOSE_BLOCKED).Select(item => item.ReleaseId), Is.EqualTo(new Guid?[] { Release }));
            Assert.That(StepAnswers.Of(mustTestClose), Is.EqualTo("422 release-must-test-unpassed"), mustTestClose.Content);
            Assert.That(clear.Of(NeedsYouKind.CLOSE_BLOCKED), Is.Empty);
            Assert.That(StepAnswers.Of(clearClose), Is.EqualTo("200"), clearClose.Content);
        });
    }

    [Test, Category("AC7"), Category("TP-018")]
    public async Task Should_ListABlockedIssueAsYoursToItsAssigneeAndOpenWhenUnassigned_When_ItIsBlocked()
    {
        var mine = await ReleaseFileAsync(World.Manager, World.Project, "PAY refund 3DS edge", "Refunds can be paid out twice");
        var nobody = await ReleaseFileAsync(World.Manager, World.Project, "Card refund fails");
        var milos = await ReleaseFileAsync(World.Manager, World.Project, "Export to accounting");
        await ReleaseAssignAsync(mine, Nora.Id);
        await ReleaseAssignAsync(milos, World.Member.Id);
        await ReleaseBlockAsync(mine);
        await ReleaseBlockAsync(nobody);
        await ReleaseBlockAsync(milos);
        await ReleaseBlockedAtAsync(mine, TargetNow.AddMinutes(-5));

        var nora = await ReleaseReadAsync(Nora);
        var milo = await ReleaseReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Of(NeedsYouKind.ISSUE_BLOCKED).Select(item => (item.Owner, item.IssueKey, item.Title)),
                Is.EquivalentTo(new[]
                {
                    (NeedsYouOwner.YOU, (string?)mine, "Refunds can be paid out twice"),
                    (NeedsYouOwner.ANYONE, nobody, "Card refund fails"),
                }),
                "Nora: the summary where there is one, else the title");
            Assert.That(
                nora.Of(NeedsYouKind.ISSUE_BLOCKED).Where(item => item.IssueKey == mine).Select(item => item.Since),
                Is.EqualTo(new[] { TargetNow.AddMinutes(-5) }),
                "since the block");
            Assert.That(
                milo.Of(NeedsYouKind.ISSUE_BLOCKED).Select(item => (item.Owner, item.IssueKey)),
                Is.EquivalentTo(new[] { (NeedsYouOwner.ANYONE, (string?)nobody), (NeedsYouOwner.YOU, milos) }),
                "Milo");
        });
    }

    [Test, Category("AC7"), Category("AC12"), Category("TP-018")]
    public async Task Should_DropTheBlockedIssue_When_ItIsUnblocked()
    {
        var key = await ReleaseFileAsync(World.Manager, World.Project, "Card refund fails");
        await ReleaseBlockAsync(key);
        var before = await ReleaseReadAsync(Nora);

        await Api.Issues(World.Manager.Token).UnblockAsync(key, Cancellation);
        var after = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(before.Of(NeedsYouKind.ISSUE_BLOCKED).Select(item => item.IssueKey), Is.EqualTo(new[] { key }), "blocked");
            Assert.That(after.Of(NeedsYouKind.ISSUE_BLOCKED), Is.Empty, "unblocked");
        });
    }

    [Test, Category("AC2"), Category("TP-029")]
    public async Task Should_GiveEachReaderTheirOwnSplit_When_TwoMembersShareAProject()
    {
        var keys = await ReleaseCutAsync("Import supplier invoices", "Refund search");
        await ReleaseOwnAsync(Payments, World.Manager.Id);
        await ReleaseAssignAsync(keys[0], Nora.Id);
        await ReleaseAssignAsync(keys[1], World.Member.Id);
        await ReleaseFailAsync(keys[0]);
        await ReleaseFailAsync(keys[1]);
        var nobody = await ReleaseFileAsync(World.Manager, World.Project, "Export to accounting");
        var blocked = await ReleaseFileAsync(World.Manager, World.Project, "Archive old statements");
        await ReleaseAssignAsync(blocked, Nora.Id);
        await ReleaseBlockAsync(nobody);
        await ReleaseBlockAsync(blocked);

        var nora = await ReleaseReadAsync(Nora);
        var milo = await ReleaseReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Items.Select(item => (item.Owner, item.IssueKey)),
                Is.EquivalentTo(new[]
                {
                    (NeedsYouOwner.YOU, (string?)blocked),
                    (NeedsYouOwner.YOU, keys[0]),
                    (NeedsYouOwner.ANYONE, nobody),
                }),
                "Nora");
            Assert.That(nora.Total, Is.EqualTo(3), "Nora's total");
            Assert.That(
                milo.Items.Select(item => (item.Owner, item.IssueKey)),
                Is.EquivalentTo(new[] { (NeedsYouOwner.YOU, (string?)keys[1]), (NeedsYouOwner.ANYONE, nobody) }),
                "Milo");
            Assert.That(milo.Total, Is.EqualTo(2), "Milo's total");
        });
    }

    [Test, Category("AC2"), Category("TP-030")]
    public async Task Should_ListOldestFirstAcrossKindsAndProjects_When_SeveralThingsWait()
    {
        var imports = (await ReleaseCutAsync("Import supplier invoices"))[0];
        await ReleaseOwnAsync(Payments, World.Manager.Id);
        await ReleaseAssignAsync(imports, Nora.Id);
        await ReleaseFailAsync(imports);
        var export = await ReleaseFileAsync(World.Manager, World.Project, "Export to accounting");
        var quote = await ReleaseFileAsync(World.Manager, World.OtherProject, "Price list is out of date");
        var archive = await ReleaseFileAsync(World.Manager, World.Project, "Archive old statements");
        await ReleaseAssignAsync(quote, Nora.Id);
        await ReleaseAssignAsync(archive, Nora.Id);
        await ReleaseBlockAsync(export);
        await ReleaseBlockAsync(quote);
        await ReleaseBlockAsync(archive);
        await ReleaseBlockedAtAsync(archive, TargetNow.AddMinutes(-10));
        await ReleaseJudgedAtAsync(imports, TargetNow.AddMinutes(-5));
        await ReleaseBlockedAtAsync(quote, TargetNow.AddMinutes(-3));

        var nora = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(nora.Items.Select(item => item.IssueKey), Is.EqualTo(new[] { archive, imports, quote, export }), "order");
            Assert.That(
                nora.Items.Select(item => (item.ProjectId, item.ProjectKey)),
                Is.EqualTo(new[]
                {
                    (World.Project, "STK"), (World.Project, "STK"), (World.OtherProject, "STO"), (World.Project, "STK"),
                }),
                "projects");
            Assert.That(nora.Total, Is.EqualTo(4), "total");
        });
    }

    [Test, Category("AC2"), Category("TP-035")]
    public async Task Should_AnswerAnEmptyList_When_TheReaderHoldsNoProject()
    {
        var key = await ReleaseFileAsync(World.Manager, World.Project, "Card refund fails");
        await ReleaseBlockAsync(key);

        var nobody = await ReleaseReadAsync(World.NoGrant);

        Assert.Multiple(() =>
        {
            Assert.That(nobody.Items, Is.Empty, "items");
            Assert.That(nobody.Total, Is.Zero, "total");
        });
    }

    [Test, Category("AC12"), Category("TP-034")]
    public async Task Should_TakeItsItemsAway_When_AnIssueIsDeleted()
    {
        var key = await ReleaseFileAsync(World.Manager, World.Project, "Card refund fails");
        await ReleaseAssignAsync(key, World.Member.Id);
        await ReleaseBlockAsync(key);
        var before = await ReleaseReadAsync(World.Member);

        var deleted = await Api.Issues(World.Manager.Token).DeleteRawAsync(key, Cancellation);
        var after = await ReleaseReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
            Assert.That(before.Items.Select(item => item.IssueKey), Is.EqualTo(new[] { key }), "before");
            Assert.That(after.Items, Is.Empty, "after");
            Assert.That(after.Total, Is.Zero, "total after");
        });
    }

    [Test, Category("AC13"), Category("TP-031")]
    public async Task Should_NarrowToOneProject_When_AProjectIsAskedFor()
    {
        var here = await ReleaseFileAsync(World.Manager, World.Project, "Card refund fails");
        var there = await ReleaseFileAsync(World.Manager, World.OtherProject, "Price list is out of date");
        await ReleaseBlockAsync(here);
        await ReleaseBlockAsync(there);

        var narrowed = await ReleaseReadAsync(World.Member, World.OtherProject);

        Assert.Multiple(() =>
        {
            Assert.That(narrowed.Items.Select(item => item.IssueKey), Is.EqualTo(new[] { there }), "items");
            Assert.That(narrowed.Total, Is.EqualTo(1), "total");
        });
    }

    [Category("AC13"), Category("TP-031")]
    [TestCase("ungranted")]
    [TestCase("archived")]
    [TestCase("foreign")]
    [TestCase("unknown")]
    public async Task Should_AnswerNotFound_When_TheProjectAskedCannotBeRead(string which)
    {
        var projectId = await ReleaseUnreadableAsync(which);

        var response = await new ReleaseNeedsClient(Api, World.Member.Token).GetRawAsync(projectId.ToString("D"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Status, Is.EqualTo(404), response.Content);
    }

    [Test, Category("AC13"), Category("TP-031")]
    public async Task Should_AnswerBadRequest_When_TheProjectIdIsNotAUuid()
    {
        var response = await new ReleaseNeedsClient(Api, World.Member.Token).GetRawAsync("abc", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Status, Is.EqualTo(400), response.Content);
    }

    [Test, Category("AC13"), Category("TP-032")]
    public async Task Should_LeaveOutEveryProjectTheReaderCannotOpenAndArchivedOnes_When_CausesWaitThere()
    {
        var seen = await ReleaseFileAsync(World.Manager, World.Project, "Card refund fails");
        await ReleaseBlockAsync(seen);
        await ReleaseHiddenProjectAsync();
        await ReleaseArchivedProjectAsync();
        var umbra = await ReleaseFileAsync(World.Outsider, World.UmbraProject, "Another company's card");
        await ReleaseBlockAsync(umbra, World.Outsider);

        var milo = await ReleaseReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(milo.Items.Select(item => (item.ProjectId, item.IssueKey)), Is.EqualTo(new[] { (World.Project, (string?)seen) }));
            Assert.That(milo.Total, Is.EqualTo(1), "total");
        });
    }

    [Test, Category("AC25"), Category("TP-033")]
    public async Task Should_ReadThroughATokenWhatItsOwnerReads_When_TheTokenIsAPersonsOwnOrAnAssistant()
    {
        var nobody = await ReleaseFileAsync(World.Manager, World.Project, "Card refund fails");
        var mine = await ReleaseFileAsync(World.Manager, World.Project, "Export to accounting");
        await ReleaseAssignAsync(mine, World.Member.Id);
        await ReleaseBlockAsync(nobody);
        await ReleaseBlockAsync(mine);
        var personal = await ReleasePersonalTokenAsync();

        var session = await ReleaseReadAsync(World.Member);
        var assistant = await ReleaseReadAsync(World.MemberAssistant);
        var token = await ReleaseReadAsync(personal);

        var expected = new[] { (NeedsYouOwner.ANYONE, (string?)nobody), (NeedsYouOwner.YOU, mine) };
        Assert.Multiple(() =>
        {
            Assert.That(session.Items.Select(item => (item.Owner, item.IssueKey)), Is.EquivalentTo(expected), "session");
            Assert.That(assistant.Items.Select(item => (item.Owner, item.IssueKey)), Is.EquivalentTo(expected), "assistant");
            Assert.That(token.Items.Select(item => (item.Owner, item.IssueKey)), Is.EquivalentTo(expected), "personal token");
        });
    }

    [Test, Category("AC25"), Category("TP-033")]
    public async Task Should_ReadNothing_When_TheTokensProjectIsArchived()
    {
        var key = await ReleaseFileAsync(World.Manager, World.Project, "Card refund fails");
        await ReleaseBlockAsync(key);
        var before = await ReleaseReadAsync(World.MemberAssistant);

        await ReleaseArchiveAsync(World.Project);
        var after = await ReleaseReadAsync(World.MemberAssistant);

        Assert.Multiple(() =>
        {
            Assert.That(before.Total, Is.EqualTo(1), "before");
            Assert.That(after.Items, Is.Empty, "items after");
            Assert.That(after.Total, Is.Zero, "total after");
        });
    }

    [Test, Category("AC25"), Category("TP-033")]
    public async Task Should_AnswerUnauthorized_When_NoCredentialIsSent()
    {
        var response = await new ReleaseNeedsClient(Api, null).GetRawAsync(null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
    }
}

/// <summary>Needs you for what a finished runbook run leaves: outcomes waiting for a check and unconfirmed assumptions.</summary>
[TestFixture]
public sealed class NeedsYouRunTests : ReleaseRunNeedsTest
{
    [Test, Category("AC4"), Category("TP-012")]
    public async Task Should_ListAWaitingOutcomeToThePartOwnerElseTheStarter_When_ARunLeavesItUnrecorded()
    {
        var cards = await ReleaseCutCarriedAsync(("Import supplier invoices", Payments), ("Export to accounting", Checkout));
        var first = await ReleaseRunAsync(World.Member, Payments, [(cards[0].TestId, RunStartBodies.Failed("The total is wrong."))]);
        await ReleaseOwnAsync(Payments, Nora.Id);
        var second = await ReleaseRunAsync(Nora, Checkout, [(cards[1].TestId, RunStartBodies.Failed("The file is empty."))]);
        await ReleaseOwnAsync(Checkout, null);
        await ReleaseStartedEarlierAsync();

        var nora = await ReleaseReadAsync(Nora);
        var milo = await ReleaseReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Of(NeedsYouKind.RUN_CHECK)
                    .Select(item => (item.Owner, item.IssueKey, item.Title, item.ReleaseId, item.RunId, (DateTimeOffset?)item.Since)),
                Is.EquivalentTo(new[]
                {
                    (NeedsYouOwner.YOU, (string?)cards[0].Key, "Import supplier invoices", (Guid?)Release, (Guid?)first.Id, first.FinishedAt),
                    (NeedsYouOwner.YOU, cards[1].Key, "Export to accounting", Release, second.Id, second.FinishedAt),
                }),
                "Nora owns one part and started the run of the unowned one");
            Assert.That(milo.Of(NeedsYouKind.RUN_CHECK), Is.Empty, "Milo started a run of a part somebody else owns");
        });
    }

    [Test, Category("AC4"), Category("AC12"), Category("TP-012")]
    public async Task Should_DropTheWaitingOutcome_When_AVerdictFollowsTheRunOrTheReleaseCloses()
    {
        var cards = await ReleaseCutCarriedAsync(("Import supplier invoices", Payments), ("Refund search", Payments));
        await ReleaseRunAsync(
            Nora,
            Payments,
            [
                (cards[0].TestId, RunStartBodies.Failed("The total is wrong.")),
                (cards[1].TestId, RunStartBodies.Failed("No rows.")),
            ]);
        await ReleaseRunsAgeAsync();
        var waiting = await ReleaseReadAsync(Nora);

        await ReleaseJudgeAsync(cards[0].Key, VerdictBodies.Passed());
        var judged = await ReleaseReadAsync(Nora);
        await RunStartCloseAsync(cards[1].Key);
        var closed = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(
                waiting.Of(NeedsYouKind.RUN_CHECK).Select(item => item.IssueKey),
                Is.EquivalentTo(new[] { cards[0].Key, cards[1].Key }),
                "both wait");
            Assert.That(
                judged.Of(NeedsYouKind.RUN_CHECK).Select(item => item.IssueKey), Is.EqualTo(new[] { cards[1].Key }), "one judged");
            Assert.That(closed.Of(NeedsYouKind.RUN_CHECK), Is.Empty, "closed");
        });
    }

    [Test, Category("AC4"), Category("AC12"), Category("TP-013")]
    public async Task Should_CountTheUnconfirmedAssumptionsForThePartOwner_When_ARunFinishesWithThem()
    {
        var cards = await ReleaseCutCarriedAsync(("Import supplier invoices", Payments));
        var run = await ReleaseRunAsync(
            World.Member,
            Payments,
            [(cards[0].TestId, RunStartBodies.Passed("The total matches."))],
            [ReleaseAssumption("Is the staging bank the real one?"), ReleaseAssumption("Is VAT included?")]);
        await ReleaseOwnAsync(Payments, Nora.Id);
        await ReleaseStartedEarlierAsync();

        var both = await ReleaseReadAsync(Nora);
        var starter = await ReleaseReadAsync(World.Member);
        await ReleaseConfirmAsync(run, 0);
        var one = await ReleaseReadAsync(Nora);
        await ReleaseConfirmAsync(run, 1);
        var none = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(
                both.Of(NeedsYouKind.RUN_ASSUMPTION)
                    .Select(item => (item.Owner, item.ReleaseId, item.RunId, item.Count, (DateTimeOffset?)item.Since)),
                Is.EqualTo(new[] { (NeedsYouOwner.YOU, (Guid?)Release, (Guid?)run.Id, 2, run.FinishedAt) }),
                "two unconfirmed");
            Assert.That(starter.Of(NeedsYouKind.RUN_ASSUMPTION), Is.Empty, "the starter of a part somebody else owns");
            Assert.That(one.Of(NeedsYouKind.RUN_ASSUMPTION).Select(item => item.Count), Is.EqualTo(new[] { 1 }), "one confirmed");
            Assert.That(none.Of(NeedsYouKind.RUN_ASSUMPTION), Is.Empty, "every one confirmed");
        });
    }

    [Test, Category("AC4"), Category("AC12"), Category("TP-013")]
    public async Task Should_ListAnAssumptionToTheStarterUntilTheReleaseCloses_When_ThePartHasNoOwner()
    {
        var cards = await ReleaseCutCarriedAsync(("Export to accounting", Checkout));
        var run = await ReleaseRunAsync(
            Nora, Checkout, [(cards[0].TestId, RunStartBodies.Passed("The file opens."))], [ReleaseAssumption("Is VAT included?")]);
        await ReleaseOwnAsync(Checkout, null);
        var open = await ReleaseReadAsync(Nora);
        var other = await ReleaseReadAsync(World.Member);

        await RunStartCloseAsync(cards[0].Key);
        var closed = await ReleaseReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(
                open.Of(NeedsYouKind.RUN_ASSUMPTION).Select(item => (item.Owner, item.RunId, item.Count)),
                Is.EqualTo(new[] { (NeedsYouOwner.YOU, (Guid?)run.Id, 1) }),
                "the starter's");
            Assert.That(other.Of(NeedsYouKind.RUN_ASSUMPTION), Is.Empty, "not another's");
            Assert.That(closed.Of(NeedsYouKind.RUN_ASSUMPTION), Is.Empty, "closed");
        });
    }

    [Test, Category("AC4"), Category("TP-037")]
    public async Task Should_AgreeWithTheRunPage_When_ANewerRunPassesWhatAnEarlierOneHeld()
    {
        var cards = await ReleaseCutCarriedAsync(("Import supplier invoices", Payments), ("Refund search", Payments));
        await ReleaseJudgeAsync(cards[1].Key, VerdictBodies.Failed("No rows."));
        await VerdictLetTimePassAsync();
        await VerdictMoveAsync(cards[1].Key, IssueStatusRole.DONE);
        var first = await ReleaseRunAsync(
            Nora,
            Payments,
            [
                (cards[0].TestId, RunStartBodies.Failed("The total is wrong.")),
                (cards[1].TestId, RunStartBodies.Passed("The API lists the rows.", "API_ONLY")),
            ]);
        await ReleaseRunsAgeAsync();
        var second = await ReleaseRunAsync(
            Nora,
            Payments,
            [
                (cards[0].TestId, RunStartBodies.Passed("The total matches.")),
                (cards[1].TestId, RunStartBodies.Passed("The rows show.")),
            ]);

        var home = await ReleaseReadAsync(Nora);
        var pages = new[]
        {
            await NoraRuns.GetAsync(Release, first.Id, Cancellation),
            await NoraRuns.GetAsync(Release, second.Id, Cancellation),
        };

        var waiting = new[] { (first.Id, cards[0].Key), (second.Id, cards[0].Key) };
        Assert.Multiple(() =>
        {
            Assert.That(
                home.Of(NeedsYouKind.RUN_CHECK).Select(item => (item.RunId.GetValueOrDefault(), item.IssueKey)),
                Is.EquivalentTo(waiting),
                "Home");
            Assert.That(
                pages.SelectMany(run => run.Issues.Where(issue => issue.Waiting != null && !issue.Resolved).Select(issue => (run.Id, issue.Key))),
                Is.EquivalentTo(waiting),
                "run pages");
        });
    }
}

/// <summary>Needs you for open findings: a bug and a question, their owners, and the findings of a closed release.</summary>
[TestFixture]
public sealed class NeedsYouFindingTests : LogFindingTest
{
    [Test, Category("AC5"), Category("TP-014")]
    public async Task Should_ListAnOpenBugFindingToItsOwnerAndOpenWhenUnowned_When_ItsReleaseIsCutOrClosed()
    {
        var mine = await LogRecordF1Async();
        var recorded = await LogRecordF3Async();
        var unowned = await new RecFindingClient(Api, World.Manager.Token)
            .AssignAsync(Release, recorded.Id, RecBodies.Assign(null, recorded.RowVersion), Cancellation);
        await LogRecordF4Async();
        var needs = new ReleaseNeedsClient(Api, Nora.Token);

        var cut = await needs.GetAsync(null, Cancellation);
        await LogCloseTheReleaseAsync();
        var closed = await needs.GetAsync(null, Cancellation);

        var expected = new[]
        {
            (NeedsYouOwner.YOU, (Guid?)mine.Id, (Guid?)Release),
            (NeedsYouOwner.ANYONE, unowned.Id, Release),
        };
        Assert.Multiple(() =>
        {
            Assert.That(
                cut.Of(NeedsYouKind.FINDING).Select(item => (item.Owner, item.FindingId, item.ReleaseId)),
                Is.EquivalentTo(expected),
                "cut release");
            Assert.That(
                cut.Of(NeedsYouKind.FINDING).Where(item => item.FindingId == mine.Id).Select(item => item.Since),
                Is.EqualTo(new[] { mine.CreatedAt }),
                "since the report");
            Assert.That(
                closed.Of(NeedsYouKind.FINDING).Select(item => (item.Owner, item.FindingId, item.ReleaseId)),
                Is.EquivalentTo(expected),
                "closed release");
        });
    }

    [Test, Category("AC5"), Category("AC12"), Category("TP-014")]
    public async Task Should_DropTheFinding_When_ItIsLoggedOrClosed()
    {
        var logged = await LogRecordF1Async();
        var closed = await LogRecordF3Async();
        var needs = new ReleaseNeedsClient(Api, Nora.Token);
        var before = await needs.GetAsync(null, Cancellation);

        await MemberFindings.LogAsync(logged.Id, LogFindingBodies.NewBug(logged.RowVersion), Cancellation);
        await MemberFindings.CloseAsync(
            closed.Id, LogFindingBodies.Close("CANNOT_REPRODUCE", closed.RowVersion, "Tried again."), Cancellation);
        var after = await needs.GetAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                before.Of(NeedsYouKind.FINDING).Select(item => item.FindingId),
                Is.EquivalentTo(new Guid?[] { logged.Id, closed.Id }),
                "open");
            Assert.That(after.Of(NeedsYouKind.FINDING), Is.Empty, "logged and closed");
        });
    }

    [Test, Category("AC5"), Category("AC12"), Category("TP-015")]
    public async Task Should_ListAnOpenQuestionThenTheBugItIsRuled_When_ItsReleaseHasClosed()
    {
        var mine = await LogRecordF2Async();
        var recorded = await LogRecordAsync(LogFindingBodies.F2(Shop.Story));
        var unowned = await new RecFindingClient(Api, World.Manager.Token)
            .AssignAsync(Release, recorded.Id, RecBodies.Assign(null, recorded.RowVersion), Cancellation);
        var ruling = LogFindingBodies.F2(Shop.Story)
            .With("kind", "BUG")
            .With("expected", "A refund of 0.00 EUR is refused.")
            .With("decidedBy", "Payments guide, section Refunds");
        var needs = new ReleaseNeedsClient(Api, Nora.Token);

        var cut = await needs.GetAsync(null, Cancellation);
        var milo = await new ReleaseNeedsClient(Api, World.Member.Token).GetAsync(null, Cancellation);
        await LogCloseTheReleaseAsync();
        var closed = await needs.GetAsync(null, Cancellation);
        await MemberFindings.UpdateAsync(mine.Id, LogFindingBodies.Update(ruling, mine.RowVersion), Cancellation);
        var ruled = await needs.GetAsync(null, Cancellation);
        await MemberFindings.CloseAsync(
            unowned.Id, LogFindingBodies.Close("NOT_A_BUG", unowned.RowVersion, "A refund of nothing is allowed."), Cancellation);
        var answered = await needs.GetAsync(null, Cancellation);

        var expected = new[] { (NeedsYouOwner.YOU, (Guid?)mine.Id), (NeedsYouOwner.ANYONE, unowned.Id) };
        Assert.Multiple(() =>
        {
            Assert.That(
                cut.Of(NeedsYouKind.FINDING_QUESTION).Select(item => (item.Owner, item.FindingId)),
                Is.EquivalentTo(expected),
                "cut release");
            Assert.That(
                closed.Of(NeedsYouKind.FINDING_QUESTION).Select(item => (item.Owner, item.FindingId)),
                Is.EquivalentTo(expected),
                "closed release");
            Assert.That(
                milo.Of(NeedsYouKind.FINDING_QUESTION).Select(item => (item.Owner, item.FindingId)),
                Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, (Guid?)unowned.Id) }),
                "not another's");
            Assert.That(
                ruled.Of(NeedsYouKind.FINDING).Select(item => (item.Owner, item.FindingId)),
                Is.EqualTo(new[] { (NeedsYouOwner.YOU, (Guid?)mine.Id) }),
                "ruled a bug");
            Assert.That(
                ruled.Of(NeedsYouKind.FINDING_QUESTION).Select(item => item.FindingId),
                Is.EqualTo(new Guid?[] { unowned.Id }),
                "still a question");
            Assert.That(answered.Of(NeedsYouKind.FINDING_QUESTION), Is.Empty, "closed");
        });
    }

    [Test, Category("AC5"), Category("TP-039")]
    public async Task Should_NumberAsTheReleasePagesOpenFindings_When_SomeAreLoggedAndClosed()
    {
        var manager = new RecFindingClient(Api, World.Manager.Token);
        var bug = await LogRecordF1Async();
        var question = await LogRecordF2Async();
        var plain = await LogRecordF3Async();
        var logged = await LogRecordAsync(LogFindingBodies.Bug("The receipt has no date", null));
        var closed = await LogRecordAsync(LogFindingBodies.Bug("The list is not sorted", null));
        await manager.AssignAsync(Release, bug.Id, RecBodies.Assign(null, bug.RowVersion), Cancellation);
        await manager.AssignAsync(Release, question.Id, RecBodies.Assign(null, question.RowVersion), Cancellation);
        await manager.AssignAsync(Release, plain.Id, RecBodies.Assign(null, plain.RowVersion), Cancellation);
        await MemberFindings.LogAsync(logged.Id, LogFindingBodies.NewBug(logged.RowVersion), Cancellation);
        await MemberFindings.CloseAsync(
            closed.Id, LogFindingBodies.Close("CANNOT_REPRODUCE", closed.RowVersion, "Tried again."), Cancellation);

        var home = await new ReleaseNeedsClient(Api, World.Member.Token).GetAsync(null, Cancellation);
        var page = await ContentsAsync(Release);

        var items = home.Items.Where(item => item.Kind is NeedsYouKind.FINDING or NeedsYouKind.FINDING_QUESTION);
        Assert.Multiple(() =>
        {
            Assert.That(items.Select(item => item.FindingId), Is.EquivalentTo(new Guid?[] { bug.Id, question.Id, plain.Id }), "Home");
            Assert.That(page.OpenFindingCount, Is.EqualTo(3), "release page");
        });
    }
}

/// <summary>Needs you for a merged pull request whose issue could not enter a release.</summary>
[TestFixture]
public sealed class NeedsYouMergeWaitingTests : PullRequestTest
{
    [Test, Category("AC7"), Category("AC12"), Category("TP-019")]
    public async Task Should_ListAWaitingMergeToItsAssigneeAndOpenWhenUnassigned_When_ItNeedsAStack()
    {
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard");
        var mine = await Scenes.WaitingForAStackAsync(hook, 501, "Import supplier invoices");
        var theirs = await Scenes.WaitingForAStackAsync(hook, 502, "Export to accounting");
        await Api.Issues(World.Manager.Token).UpdateAsync(theirs, new CaseBody().With("assigneeId", World.Peer.Id), Cancellation);
        var nobody = await Flow.TaskInAsync(World.Yard, "To do", "Archive old statements", assigned: false);
        await Flow.DeliverAsync(hook, hook.Opened(503, $"{nobody} x", 1));
        await Flow.DeliverAsync(hook, hook.Merged(503, $"{nobody} x", 2));
        var milos = new ReleaseNeedsClient(Api, World.Member.Token);

        var waiting = await milos.GetAsync(null, Cancellation);
        var peer = await new ReleaseNeedsClient(Api, World.Peer.Token).GetAsync(null, Cancellation);
        await Scenes.ClearWaitingAsync("dropped on In release with a stack", hook, mine);
        var cleared = await milos.GetAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                waiting.Of(NeedsYouKind.MERGE_WAITING).Select(item => (item.Owner, item.IssueKey, item.Title)),
                Is.EquivalentTo(new[]
                {
                    (NeedsYouOwner.YOU, (string?)mine, "Import supplier invoices"),
                    (NeedsYouOwner.ANYONE, nobody, "Archive old statements"),
                }),
                "Milo");
            Assert.That(waiting.Of(NeedsYouKind.MERGE_WAITING).Where(item => item.Since == default), Is.Empty, "each has a since");
            Assert.That(
                peer.Of(NeedsYouKind.MERGE_WAITING).Select(item => (item.Owner, item.IssueKey)),
                Is.EquivalentTo(new[] { (NeedsYouOwner.YOU, (string?)theirs), (NeedsYouOwner.ANYONE, nobody) }),
                "the other Member");
            Assert.That(
                cleared.Of(NeedsYouKind.MERGE_WAITING).Select(item => item.IssueKey),
                Is.EqualTo(new[] { nobody }),
                "once mine entered a release");
        });
    }

    [Test, Category("AC7"), Category("TP-019")]
    public async Task Should_ListAWaitingMergeToItsAssigneeOnly_When_TheMoveIsNotAllowed()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Scenes.WaitingForAMoveAsync(solo, hook, 601);

        var assignee = await new ReleaseNeedsClient(Api, World.Member.Token).GetAsync(null, Cancellation);
        var peer = await new ReleaseNeedsClient(Api, World.Peer.Token).GetAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                assignee.Of(NeedsYouKind.MERGE_WAITING).Select(item => (item.Owner, item.IssueKey)),
                Is.EqualTo(new[] { (NeedsYouOwner.YOU, (string?)key) }),
                "the assignee");
            Assert.That(peer.Of(NeedsYouKind.MERGE_WAITING), Is.Empty, "another");
        });
    }

    [Test, Category("AC7"), Category("AC12"), Category("TP-028")]
    public async Task Should_ListItToEveryoneButTheAssignee_When_TheMergeNeedsASecondPerson()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Scenes.WaitingForASecondPersonAsync(solo, hook, 801);
        var assignees = new ReleaseNeedsClient(Api, World.Member.Token);
        var peers = new ReleaseNeedsClient(Api, World.Peer.Token);

        var assignee = await assignees.GetAsync(null, Cancellation);
        var peer = await peers.GetAsync(null, Cancellation);
        var manager = await new ReleaseNeedsClient(Api, World.Manager.Token).GetAsync(null, Cancellation);
        await Api.Issues(World.Manager.Token).UpdateAsync(key, new CaseBody().With("assigneeId", null), Cancellation);
        var unassigned = await assignees.GetAsync(null, Cancellation);
        var moved = await Api.Issues(World.Peer.Token).IncludeRawAsync(key, Cancellation);
        var after = await peers.GetAsync(null, Cancellation);

        var open = new[] { (NeedsYouOwner.ANYONE, (string?)key) };
        Assert.Multiple(() =>
        {
            Assert.That(assignee.Of(NeedsYouKind.MERGE_WAITING), Is.Empty, "the assignee");
            Assert.That(peer.Of(NeedsYouKind.MERGE_WAITING).Select(item => (item.Owner, item.IssueKey)), Is.EqualTo(open), "a Member");
            Assert.That(
                manager.Of(NeedsYouKind.MERGE_WAITING).Select(item => (item.Owner, item.IssueKey)), Is.EqualTo(open), "the Manager");
            Assert.That(
                unassigned.Of(NeedsYouKind.MERGE_WAITING).Select(item => (item.Owner, item.IssueKey)),
                Is.EqualTo(open),
                "with no assignee, everyone");
            Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.OK), moved.Content);
            Assert.That(after.Of(NeedsYouKind.MERGE_WAITING), Is.Empty, "once a second person moved it");
        });
    }
}
