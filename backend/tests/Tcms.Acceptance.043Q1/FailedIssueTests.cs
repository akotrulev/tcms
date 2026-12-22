using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// What a verdict does to the issue (spec <c>docs/specs/2026-12-20-test-and-close-a-release-design.md</c>, AC5's move back to Working, AC6
/// and AC11): a failure sends it back to Working in the same release, a pass moves it to Done, and the contents say where each stands.
/// </summary>
public sealed class FailedIssueTests : VerdictTest
{
    [Test, Category("AC5"), Category("AC6"), Category("TP-025")]
    public async Task Should_SendTheIssueBackToWorking_And_ReadReadyToReTest_When_ItIsDoneAgain()
    {
        var key = (await VerdictCutAsync(1))[0];

        var failed = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        var afterFail = await VerdictStatusAsync(key);
        var placement = await PlacementAsync(key);
        await VerdictLetTimePassAsync();
        await VerdictMoveAsync(key, IssueStatusRole.DONE);
        var again = await VerdictRowAsync(key);
        var passed = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Passed(failed.Verdict?.Id), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(failed.Status.Name, Is.EqualTo("Working"), "the answer");
            Assert.That(failed.TestState, Is.EqualTo(IssueTestState.FAILED));
            Assert.That(afterFail, Is.EqualTo("Working"));
            Assert.That(placement.ReleaseId, Is.EqualTo(Release), "it stays in the release");
            Assert.That(placement.IncludedAt, Is.Not.Null);
            Assert.That(again.TestState, Is.EqualTo(IssueTestState.RETEST));
            Assert.That(again.Status.Name, Is.EqualTo("Done"));
            Assert.That(passed.TestState, Is.EqualTo(IssueTestState.PASSED));
            Assert.That(passed.Status.Name, Is.EqualTo("Done"));
        });
    }

    [Test, Category("AC5"), Category("AC6"), Category("TP-026")]
    public async Task Should_KeepTheStatusAndTheVerdict_When_NothingIsToMoveOrTheWorkflowRefuses()
    {
        var keys = await VerdictCutAsync(3);
        var (working, inReview, stuck) = (keys[0], keys[1], keys[2]);
        await VerdictMoveAsync(working, IssueStatusRole.WORKING);
        await VerdictMoveAsync(inReview, IssueStatusRole.IN_REVIEW);
        var workflows = Api.Workflows(World.Manager.Token);
        var document = await workflows.GetAsync(World.Project, Cancellation);
        var done = document.Statuses.Single(status => status.Role == IssueStatusRole.DONE).Id;
        var back = document.Statuses.Single(status => status.Role == IssueStatusRole.WORKING).Id;
        await workflows.PutAsync(World.Project, document.WithoutMove(done, back), Cancellation);
        await VerdictLetTimePassAsync();

        var onWorking = await MemberVerdicts.RecordAsync(Release, working, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        var onReview = await MemberVerdicts.RecordAsync(Release, inReview, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        var refused = await MemberVerdicts.RecordAsync(Release, stuck, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        var statuses = new[] { await VerdictStatusAsync(working), await VerdictStatusAsync(inReview), await VerdictStatusAsync(stuck) };
        var stuckRow = await VerdictRowAsync(stuck);
        var stuckHistory = await VerdictHistoryAsync(stuck);

        Assert.Multiple(() =>
        {
            Assert.That(statuses, Is.EqualTo(new[] { "Working", "In review", "Done" }));
            Assert.That(
                new[] { onWorking.TestState, onReview.TestState, refused.TestState },
                Is.All.EqualTo(IssueTestState.FAILED));
            Assert.That(stuckRow.TestState, Is.EqualTo(IssueTestState.FAILED), "done since before the check");
            Assert.That(stuckRow.Status.Name, Is.EqualTo("Done"));
            Assert.That(stuckHistory.Select(verdict => verdict.Result), Is.EqualTo(new[] { TestVerdictResult.FAIL }), "the verdict stands");
        });
    }

    [Test, Category("AC6"), Category("TP-027")]
    public async Task Should_MoveAPassedIssueToDone_UnlessReviewToCloseRefusesIt()
    {
        var unfinished = await VerdictDoneAsync("API: refunds");
        var ownWork = await VerdictDoneAsync("Staff refund list");
        var othersWork = await VerdictDoneAsync("API: password reset");
        foreach (var key in new[] { ownWork, othersWork })
        {
            await Api.Issues(World.Manager.Token)
                .UpdateAsync(key, new CaseBody().With("assigneeId", World.Manager.Id), Cancellation);
        }

        await CutAsync(Release);
        await ReviewToCloseOnAsync();
        foreach (var key in new[] { unfinished, ownWork, othersWork })
        {
            await VerdictMoveAsync(key, IssueStatusRole.WORKING);
        }

        var moved = await MemberVerdicts.RecordAsync(Release, unfinished, VerdictBodies.Passed(), Cancellation);
        var held = await ManagerVerdicts.RecordAsync(Release, ownWork, VerdictBodies.Passed(), Cancellation);
        var other = await MemberVerdicts.RecordAsync(Release, othersWork, VerdictBodies.Passed(), Cancellation);
        var statuses = new[]
        {
            await VerdictStatusAsync(unfinished), await VerdictStatusAsync(ownWork), await VerdictStatusAsync(othersWork),
        };
        var placement = await PlacementAsync(unfinished);

        Assert.Multiple(() =>
        {
            Assert.That(statuses, Is.EqualTo(new[] { "Done", "Working", "Done" }));
            Assert.That(
                new[] { moved.TestState, held.TestState, other.TestState }, Is.All.EqualTo(IssueTestState.PASSED), "each pass is recorded");
            Assert.That(held.Status.Name, Is.EqualTo("Working"), "the assignee's own pass leaves the status");
            Assert.That(placement.ReleaseId, Is.EqualTo(Release), "done in the same release");
        });
    }

    [Test, Category("AC6"), Category("TP-028")]
    public async Task Should_TakeBackOnlyTheMoveAFailureMade_When_ItIsClearedOrChangedToNotTested()
    {
        var keys = await VerdictCutAsync(7);
        var (cleared, notTested, failedTwice, inReview, workingFirst, doneAgain, passed) =
            (keys[0], keys[1], keys[2], keys[3], keys[4], keys[5], keys[6]);
        await VerdictMoveAsync(workingFirst, IssueStatusRole.WORKING);
        await VerdictMoveAsync(passed, IssueStatusRole.WORKING);
        await VerdictLetTimePassAsync();

        var one = await FailAsync(cleared);
        await ClearAsync(cleared, one);

        var two = await FailAsync(notTested);
        await MemberVerdicts.RecordAsync(Release, notTested, VerdictBodies.NotTested("No test account", two), Cancellation);

        var first = await FailAsync(failedTwice);
        var second = (await MemberVerdicts.RecordAsync(
            Release, failedTwice, VerdictBodies.Failed("Still wrong", first), Cancellation)).Verdict?.Id;
        await VerdictLetTimePassAsync();
        await ClearAsync(failedTwice, second);

        var four = await FailAsync(inReview);
        await VerdictMoveAsync(inReview, IssueStatusRole.IN_REVIEW);
        await ClearAsync(inReview, four);

        var five = await FailAsync(workingFirst);
        await ClearAsync(workingFirst, five);

        var six = await FailAsync(doneAgain);
        await VerdictMoveAsync(doneAgain, IssueStatusRole.DONE);
        await ClearAsync(doneAgain, six);

        var seven = (await MemberVerdicts.RecordAsync(Release, passed, VerdictBodies.Passed(), Cancellation)).Verdict?.Id;
        await ClearAsync(passed, seven);

        var contents = await ContentsAsync(Release);
        var twiceHistory = await VerdictHistoryAsync(failedTwice);
        var statuses = keys.Select(key => Row(contents, key).Status.Name).ToArray();
        var states = keys.Select(key => Row(contents, key).TestState).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(statuses, Is.EqualTo(new[] { "Done", "Done", "Done", "In review", "Working", "Done", "Done" }));
            Assert.That(
                states,
                Is.EqualTo(new[]
                {
                    IssueTestState.TO_TEST, IssueTestState.NOT_TESTED, IssueTestState.TO_TEST, IssueTestState.TO_TEST,
                    IssueTestState.TO_TEST, IssueTestState.TO_TEST, IssueTestState.TO_TEST,
                }));
            Assert.That(
                twiceHistory.Select(verdict => verdict.Result),
                Is.EqualTo(new[] { TestVerdictResult.CLEARED, TestVerdictResult.FAIL, TestVerdictResult.FAIL }));
        });
    }

    [Test, Category("AC5"), Category("TP-029")]
    public async Task Should_RefuseAsFrozen_When_AFailedIssueIsMovedOutOfItsRelease()
    {
        var key = (await VerdictCutAsync(1))[0];
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        var before = await PlacementAsync(key);
        var issues = Api.Issues(World.Manager.Token);

        var otherStack = await issues.UpdateRawAsync(key, new CaseBody().With("stackId", frontend.Stack), Cancellation);
        var noStack = await issues.UpdateRawAsync(key, new CaseBody().With("stackId", null), Cancellation);
        var noRelease = await issues.UpdateRawAsync(key, new CaseBody().With("release", "NONE"), Cancellation);
        var retargeted = await issues.UpdateRawAsync(key, new CaseBody().With("release", "TARGET"), Cancellation);
        var included = await issues.IncludeRawAsync(key, Cancellation);
        var excluded = await issues.ExcludeRawAsync(key, Cancellation);
        var deleted = await issues.DeleteRawAsync(key, Cancellation);
        var after = await PlacementAsync(key);
        var status = await VerdictStatusAsync(key);

        Assert.Multiple(() =>
        {
            AssertProblem(otherStack, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(noStack, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(noRelease, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(retargeted, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(included, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(excluded, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(deleted, HttpStatusCode.UnprocessableEntity, "release-frozen");
            Assert.That(after, Is.EqualTo(before), "still in the release, not deleted");
            Assert.That(status, Is.EqualTo("Working"));
        });
    }

    [Test, Category("AC6"), Category("TP-030")]
    public async Task Should_StillReadFailedAndSayTheFixWaits_When_AMergeIsHeldForASecondPerson()
    {
        var key = (await VerdictCutAsync(1))[0];
        var failed = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        await VerdictLetTimePassAsync();
        await SqlAsync("UPDATE issue SET merge_waiting = 'NEEDS_SECOND_PERSON' WHERE issue_key = @key", ("key", key));

        var row = await VerdictRowAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(failed.TestState, Is.EqualTo(IssueTestState.FAILED));
            Assert.That(row.TestState, Is.EqualTo(IssueTestState.FAILED));
            Assert.That(row.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_SECOND_PERSON));
        });
    }

    [Test, Category("AC11"), Category("AC21"), Category("TP-031")]
    public async Task Should_CarryEachIssuesStatusMustTestStateAndLatestVerdict_When_TheContentsAreRead()
    {
        var keys = await VerdictCutAsync(8);
        var (none, wiped, passedThenMoved, notTestedThenMoved, failed, retest, fixStarted, passed) =
            (keys[0], keys[1], keys[2], keys[3], keys[4], keys[5], keys[6], keys[7]);

        var recorded = (await MemberVerdicts.RecordAsync(Release, wiped, VerdictBodies.Passed(), Cancellation)).Verdict?.Id;
        await ClearAsync(wiped, recorded);
        await MemberVerdicts.RecordAsync(Release, passedThenMoved, VerdictBodies.Passed(), Cancellation);
        await VerdictMoveAsync(passedThenMoved, IssueStatusRole.WORKING);
        await MemberVerdicts.RecordAsync(Release, notTestedThenMoved, VerdictBodies.NotTested("No test account"), Cancellation);
        await VerdictMoveAsync(notTestedThenMoved, IssueStatusRole.WORKING);
        await FailAsync(failed);
        await FailAsync(retest);
        await VerdictMoveAsync(retest, IssueStatusRole.DONE);
        await FailAsync(fixStarted);
        await VerdictMoveAsync(fixStarted, IssueStatusRole.IN_REVIEW);
        await Api.Issues(World.Member.Token).UpdateAsync(passed, VerdictBodies.MustTest(true), Cancellation);
        var file = await VerdictDraftAsync(World.Member, "shot.png", "image/png");
        var note = $"Looks right {Media.MediaText.Reference(file)}";
        await MemberVerdicts.RecordAsync(Release, passed, VerdictBodies.Passed(surface: "API_ONLY", note: note), Cancellation);

        var contents = await ContentsAsync(Release);

        var rows = keys.Select(key => Row(contents, key)).ToArray();
        var last = Row(contents, passed);
        Assert.Multiple(() =>
        {
            Assert.That(
                rows.Select(row => row.TestState),
                Is.EqualTo(new[]
                {
                    IssueTestState.TO_TEST, IssueTestState.TO_TEST, IssueTestState.PASSED, IssueTestState.NOT_TESTED,
                    IssueTestState.FAILED, IssueTestState.RETEST, IssueTestState.FAILED, IssueTestState.PASSED,
                }));
            Assert.That(
                rows.Select(row => row.Status.Name),
                Is.EqualTo(new[] { "Done", "Done", "Working", "Working", "Working", "Done", "In review", "Done" }));
            Assert.That(
                rows.Select(row => row.Verdict?.Result),
                Is.EqualTo(new TestVerdictResult?[]
                {
                    null, TestVerdictResult.CLEARED, TestVerdictResult.PASS, TestVerdictResult.NOT_TESTED,
                    TestVerdictResult.FAIL, TestVerdictResult.FAIL, TestVerdictResult.FAIL, TestVerdictResult.PASS,
                }));
            Assert.That(rows.Select(row => row.MustTest), Is.EqualTo(new[] { false, false, false, false, false, false, false, true }));
            Assert.That(Row(contents, none).Verdict, Is.Null);
            Assert.That(last.Verdict?.Checked, Is.EqualTo(CheckedSurface.API_ONLY));
            Assert.That(last.Verdict?.Note, Is.EqualTo(note));
            Assert.That(last.Verdict?.FileCount, Is.EqualTo(1));
            Assert.That(last.Verdict?.RecordedBy.Id, Is.EqualTo(World.Member.Id));
            Assert.That(last.Verdict?.RecordedAt, Is.EqualTo(TargetNow));
            Assert.That(last.Verdict?.ReleaseId, Is.EqualTo(Release));
            Assert.That(last.Verdict?.StackName, Is.EqualTo("Backend"));
            Assert.That(last.Verdict?.Version, Is.EqualTo("2.4.0"));
        });
    }

    /// <summary>The Member fails the issue, which has no verdict yet; then a minute passes, so what happens next is later than the failure.</summary>
    private async Task<Guid?> FailAsync(string key)
    {
        var row = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        await VerdictLetTimePassAsync();
        return row.Verdict?.Id;
    }

    private Task ClearAsync(string key, Guid? replaces) => MemberVerdicts.ClearAsync(Release, key, replaces, Cancellation);

    private async Task ReviewToCloseOnAsync()
    {
        var response = await Api.Projects(World.Manager.Token).UpdateSettingsRawAsync(
            World.Project,
            new ProjectSettingsUpdate(
                authorMayApproveOwnWork: false,
                editAfterApproval: EditAfterApproval.RETAIN,
                releaseAreaLimit: 9,
                requireApprovedCaseForRun: false,
                requiredPeerReviews: 0,
                reviewEnabledCase: false,
                reviewEnabledDoc: false,
                reviewEnabledIssue: true,
                reviewEnabledPlan: false,
                reviewEnabledSuite: false,
                trackTime: null),
            Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT …/settings: {response.Content}");
    }
}
