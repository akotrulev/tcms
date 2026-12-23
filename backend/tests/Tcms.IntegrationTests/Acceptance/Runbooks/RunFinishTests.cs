using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// Finishing a run: each issue's outcome, what is recorded and what waits, the verdict that names its run, assumptions and the finished
/// run that never changes (spec <c>docs/specs/2026-12-20-runbooks-and-runs-design.md</c>, AC6, AC9–AC18; scenarios TP-034–057 of
/// <c>docs/test-plans/045-runbooks-and-runs.md</c>). The expected values are the literals of
/// <c>docs/test-cases/045-runbooks-and-runs.md</c> (<c>W-RUN1</c>, <c>W-O</c>, <c>W-R</c>, <c>W-HS</c>). Results are read through
/// <c>getRunbookRun</c> and verdicts through the verdict operations.
/// </summary>
public sealed class RunFinishTests : RunFinAcceptanceTest
{
    [Test, Category("AC6"), Category("TP-034")]
    public async Task Should_ReadFinishedWithItsAssumptionsDeviationsAndWhatWasLeft_When_TheRunIsFinished()
    {
        var runId = await RunFinReportAsync(RunFinSaw.Passed("T1", "512.00 asked"), RunFinSaw.PassedApi("T2", "422"));
        var finish = RunFinBodies.Finish(
            assumptions:
            [
                RunFinBodies.Assumption(
                    Shop[1], "Is a refund of exactly 500.00 EUR approved by one person?", "Yes, one approver is enough.", "Yes"),
                RunFinBodies.Assumption(null, "Which browser is used?", "Chrome", null),
            ],
            deviations: [RunFinBodies.Deviation("T4 not run", "no declined card")],
            leftBehind: "Two test refunds in the sandbox shop");

        await Starter.FinishAsync(Release, runId, finish, Cancellation);
        var read = await RunFinReadAsync(runId);
        var audited = await Access.AuditRowsAsync(World.Company, "release.run_finished", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.Status, Is.EqualTo(RunbookRunStatus.FINISHED));
            Assert.That(read.FinishedAt, Is.EqualTo(TargetNow).Within(TimeSpan.FromSeconds(1)));
            Assert.That(
                read.Assumptions.Select(one => (one.IssueKey, one.Question, one.Assumed, one.Answer)),
                Is.EquivalentTo(new (string?, string, string, string?)[]
                {
                    (Shop[1], "Is a refund of exactly 500.00 EUR approved by one person?", "Yes, one approver is enough.", "Yes"),
                    (null, "Which browser is used?", "Chrome", null),
                }));
            Assert.That(
                read.Assumptions.Select(one => (one.ConfirmedBy, one.ConfirmedAt, one.Correction)),
                Is.All.EqualTo(((UserRef?)null, (DateTimeOffset?)null, (string?)null)),
                "nobody has confirmed them");
            Assert.That(read.Deviations.Select(one => (one.What, one.Why)), Is.EqualTo(new[] { ("T4 not run", "no declined card") }));
            Assert.That(read.LeftBehind, Is.EqualTo("Two test refunds in the sandbox shop"));
            Assert.That(audited.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id }));
        });
    }

    /// <summary>TC-RB-015, <c>W-O1</c> rows a to c.</summary>
    [Test, Category("AC9"), Category("TP-035")]
    public async Task Should_FailTheIssue_When_AnyTestThatCarriesItFailed()
    {
        var onScreen = await RunFinRunAsync(RunFinSaw.Failed("T1"), RunFinSaw.PassedApi("T2"));
        var throughTheApi = await RunFinRunAsync(RunFinSaw.FailedApi("T1"), RunFinSaw.PassedApi("T2"));
        var besideNotRun = await RunFinRunAsync(RunFinSaw.Failed("T1"), RunFinSaw.NotRun("T2", "No late payment"));
        var verdicts = await RunFinVerdictsAsync(1);

        Assert.Multiple(() =>
        {
            Assert.That(
                RunFinOutcome(onScreen, 1),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.FAILED, false)));
            Assert.That(
                RunFinOutcome(throughTheApi, 1),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.API_ONLY, (RunWaitingReason?)RunWaitingReason.FAILED, false)));
            Assert.That(
                RunFinOutcome(besideNotRun, 1),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.FAILED, false)));
            Assert.That(verdicts, Is.Empty, "a run records no failure");
        });
    }

    /// <summary>TC-RB-016, 017 and 018, <c>W-O2</c>.</summary>
    [Test, Category("AC9"), Category("TP-036")]
    public async Task Should_TakeTheResultGivenWithItsProof_When_TheIssueIsEvidenceOnly()
    {
        var passed = await RunFinRunAsync(
            RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop[4], "PASS", "CI run 4812 on main passed")]));
        var carriedButNotGiven = await RunFinRunAsync(RunFinSaw.PassedApi("T6"));
        var failed = await RunFinRunAsync(RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop[4], "FAIL", "CI run 4813 failed")]));
        var recorded = await RunFinVerdictsAsync(4);
        var running = await RunFinStartAsync();
        var noNote = await Starter.FinishRawAsync(
            Release, running.Id, RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop[4], "PASS", null)]), Cancellation);
        var notEvidenceOnly = await Starter.FinishRawAsync(
            Release, running.Id, RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop[1], "PASS", "CI run 4812")]), Cancellation);
        var afterRefusals = await RunFinReadAsync(running.Id);
        var notTested = await RunFinFinishAsync(
            running.Id, RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop[1], "NOT_TESTED", "no sandbox")]));

        Assert.Multiple(() =>
        {
            Assert.That(
                RunFinOutcome(passed, 4),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.EVIDENCE, (RunWaitingReason?)null, true)));
            Assert.That(RunFinIssue(passed, 4).Note, Is.EqualTo("CI run 4812 on main passed"));
            Assert.That(RunFinIssue(carriedButNotGiven, 4).Result, Is.EqualTo(RunIssueResult.NOT_TESTED), "never PASS without a note");
            Assert.That(
                RunFinOutcome(failed, 4),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.EVIDENCE, (RunWaitingReason?)RunWaitingReason.FAILED, false)));
            Assert.That(
                recorded.Select(verdict => (verdict.Result, verdict.Checked, verdict.ByRun)),
                Is.EqualTo(new[] { (TestVerdictResult.PASS, (CheckedSurface?)CheckedSurface.EVIDENCE, true) }));
            Assert.That(noNote.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), noNote.Content);
            Assert.That(notEvidenceOnly.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), notEvidenceOnly.Content);
            Assert.That((afterRefusals.Status, afterRefusals.Issues.Count), Is.EqualTo((RunbookRunStatus.RUNNING, 0)));
            Assert.That(
                (RunFinIssue(notTested, 1).Result, RunFinIssue(notTested, 1).Checked, RunFinIssue(notTested, 1).Note),
                Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, "no sandbox")));
        });
    }

    /// <summary>TC-RB-019, <c>W-O3</c>.</summary>
    [Test, Category("AC9"), Category("TP-037")]
    public async Task Should_NeverPassTheIssue_When_ItHasNoSheetEntry()
    {
        var passedTest = await RunFinRunAsync(RunFinSaw.Passed("T8"));
        var failedTest = await RunFinRunAsync(RunFinSaw.Failed("T8"));

        Assert.Multiple(() =>
        {
            Assert.That(RunFinIssue(passedTest, 8).Result, Is.EqualTo(RunIssueResult.NOT_TESTED));
            Assert.That(RunFinIssue(passedTest, 8).Checked, Is.Null);
            Assert.That(RunFinIssue(passedTest, 8).Note, Is.EqualTo("no sheet"));
            Assert.That(
                RunFinOutcome(failedTest, 8),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.FAILED, false)));
        });
    }

    /// <summary>TC-RB-020, <c>W-O4</c> rows a to c.</summary>
    [Test, Category("AC9"), Category("TP-038")]
    public async Task Should_PassOnTheSurfaceThatDecided_When_EveryCheckIsCarriedByAPassedTest()
    {
        var throughTheApi = await RunFinRunAsync(RunFinSaw.PassedApi("T1"), RunFinSaw.PassedApi("T2"));
        var oneOnScreen = await RunFinRunAsync(RunFinSaw.Passed("T1"), RunFinSaw.PassedApi("T2"));
        await RunFinAddTestAsync("T10", "Refund above the limit, again", RunFinBodies.Carry(Shop[1], RunFinCheck.K1));
        var secondCarrierUnreported = await RunFinRunAsync(RunFinSaw.PassedApi("T1"), RunFinSaw.PassedApi("T2"));
        var verdicts = await RunFinVerdictsAsync(1);

        Assert.Multiple(() =>
        {
            Assert.That(
                RunFinOutcome(throughTheApi, 1),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.API_ONLY, (RunWaitingReason?)null, true)));
            Assert.That(
                RunFinOutcome(oneOnScreen, 1),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)null, true)));
            Assert.That(
                (RunFinIssue(secondCarrierUnreported, 1).Result, RunFinIssue(secondCarrierUnreported, 1).Checked),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.API_ONLY)));
            Assert.That(
                verdicts.Select(verdict => (verdict.Result, verdict.Checked)),
                Is.EqualTo(new (TestVerdictResult, CheckedSurface?)[]
                {
                    (TestVerdictResult.PASS, CheckedSurface.API_ONLY),
                    (TestVerdictResult.PASS, CheckedSurface.SCREEN),
                    (TestVerdictResult.PASS, CheckedSurface.API_ONLY),
                }),
                "each run records its own surface, newest first");
        });
    }

    /// <summary>TC-RB-021, <c>W-O5</c>.</summary>
    [Test, Category("AC9"), Category("TP-039")]
    public async Task Should_PassOnAPassedCarrier_When_TheEntryHasNoCheckLines()
    {
        var passed = await RunFinRunAsync(RunFinSaw.Passed("T9"));
        var notRun = await RunFinRunAsync(RunFinSaw.NotRun("T9", "no data"));

        Assert.Multiple(() =>
        {
            Assert.That(
                RunFinOutcome(passed, 9),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)null, true)));
            Assert.That(RunFinIssue(notRun, 9).Result, Is.EqualTo(RunIssueResult.NOT_TESTED));
            Assert.That(RunFinIssue(notRun, 9).Checked, Is.Null);
            AssertNotRun(RunFinIssue(notRun, 9), "T9");
        });
    }

    /// <summary>TC-RB-022 and 068, <c>W-O6</c> rows a to d and a check reworded while the run is running.</summary>
    [Test, Category("AC9"), Category("TP-040")]
    public async Task Should_ReadNotTestedAndNameWhatWasNotRun_When_APartOfTheSheetWasNotCovered()
    {
        var threeOfFive = await RunFinRunAsync(RunFinSaw.Passed("T3"));
        var carrierNotRun = await RunFinRunAsync(RunFinSaw.Passed("T3"), RunFinSaw.NotRun("T4", "No declined test card"));
        var secondNotRun = await RunFinRunAsync(RunFinSaw.Passed("T1"), RunFinSaw.NotRun("T2", "No late payment"));
        await RunFinAddTestAsync("T10", "Refund as a whole", RunFinBodies.CarryIssue(Shop[1]));
        var carriedAsAWhole = await RunFinRunAsync(RunFinSaw.Passed("T10"));
        var running = await RunFinReportAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"));
        await RunFinRewriteSheetAsync(1, RunFinCheck.K1, RunFinCheck.K2Reworded);
        var reworded = await RunFinFinishAsync(running);

        RunIssue[] issues =
        [
            RunFinIssue(threeOfFive, 2),
            RunFinIssue(carrierNotRun, 2),
            RunFinIssue(secondNotRun, 1),
            RunFinIssue(carriedAsAWhole, 1),
            RunFinIssue(reworded, 1),
        ];
        Assert.Multiple(() =>
        {
            Assert.That(issues.Select(issue => issue.Result), Is.All.EqualTo(RunIssueResult.NOT_TESTED));
            Assert.That(issues.Select(issue => issue.Checked), Is.All.Null);
            AssertNotRun(issues[0], Line(RunFinCheck.K6), Line(RunFinCheck.K7));
            AssertNotRun(issues[1], Line(RunFinCheck.K6), Line(RunFinCheck.K7), "T4");
            AssertNotRun(issues[2], Line(RunFinCheck.K2), "T2");
            AssertNotRun(issues[3], Line(RunFinCheck.K1), Line(RunFinCheck.K2));
            AssertNotRun(issues[4], Line(RunFinCheck.K2Reworded));
        });
    }

    /// <summary>TC-RB-023 and 069.</summary>
    [Test, Category("AC9"), Category("TP-041")]
    public async Task Should_CountAStorysTasksAndRefuseAnIssueOfAnotherPart_When_TheRunIsFinished()
    {
        await RunFinAddTestAsync("T10", "Refund endpoint", RunFinBodies.CarryIssue(Shop[10]));
        var first = await RunFinReportAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"), RunFinSaw.Failed("T10"));
        var otherArea = await FinishNotTestedRawAsync(first, Shop[6]);
        var otherStack = await FinishNotTestedRawAsync(first, Shop[12]);
        var afterRefusals = await RunFinReadAsync(first);
        var verdictsAfterRefusals = await RunFinVerdictsAsync(1);
        var finished = await RunFinFinishAsync(
            first, RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop[3], "NOT_TESTED", "no data")]));
        var second = await RunFinReportAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"));
        await new AreaClient(Api, World.Manager.Token).MovePartAsync(Release, Shop[1], 2, Cancellation);
        var moved = await FinishNotTestedRawAsync(second, Shop[1]);
        var withoutIt = await RunFinFinishAsync(second);
        var untouched = new[]
        {
            await RunFinVerdictsAsync(2),
            await RunFinVerdictsAsync(5),
            await RunFinVerdictsAsync(9),
        };

        Assert.Multiple(() =>
        {
            AssertProblem(otherArea, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            AssertProblem(otherStack, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            Assert.That((afterRefusals.Status, afterRefusals.Issues.Count), Is.EqualTo((RunbookRunStatus.RUNNING, 0)));
            Assert.That(verdictsAfterRefusals, Is.Empty);
            Assert.That(finished.Issues.Select(issue => issue.Key), Is.EquivalentTo(new[] { Shop[1], Shop[3] }));
            Assert.That(RunFinIssue(finished, 1).Result, Is.EqualTo(RunIssueResult.FAIL), "its task's test failed");
            Assert.That(
                RunFinOutcome(finished, 3),
                Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, (RunWaitingReason?)RunWaitingReason.MUST_TEST_SCREEN, false)));
            Assert.That(RunFinIssue(finished, 3).Note, Is.EqualTo("no data"));
            AssertProblem(moved, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            Assert.That(withoutIt.Issues, Is.Empty, "an issue moved out of the part is not decided by it");
            Assert.That(untouched, Is.All.Empty);
        });
    }

    /// <summary>TC-RB-007 and 024, <c>W-RUN1</c> (recording row 9).</summary>
    [Test, Category("AC10"), Category("TP-042")]
    public async Task Should_RecordPassesAndNotTestedInTheTestersName_When_TheRunIsFinished()
    {
        await VerdictMoveAsync(Shop[1], IssueStatusRole.WORKING);
        var run = await RunFinReferenceRunAsync();
        var apiRun = await RunFinRunAsync(RunFinSaw.PassedApi("T9"));
        var screen = await RunFinVerdictsAsync(1);
        var notTested = await RunFinVerdictsAsync(2);
        var mustTest = await RunFinVerdictsAsync(3);
        var evidence = await RunFinVerdictsAsync(4);
        var failed = await RunFinVerdictsAsync(5);
        var noSheet = await RunFinVerdictsAsync(8);
        var apiOnly = await RunFinVerdictsAsync(9);
        var statuses = new[] { await RunFinStatusAsync(1), await RunFinStatusAsync(3), await RunFinStatusAsync(5) };

        var byTheRun = new[] { screen, notTested, evidence, noSheet };
        Assert.That(byTheRun.Select(history => history.Count), Is.All.EqualTo(1), "one verdict each for DPT-1, 2, 4 and 8");
        Assert.That(apiOnly, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(
                run.Issues.Select(issue => issue.Key),
                Is.EquivalentTo(new[] { Shop[1], Shop[2], Shop[3], Shop[4], Shop[5], Shop[8] }));
            Assert.That(
                RunFinOutcome(run, 1),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)null, true)));
            Assert.That(
                RunFinOutcome(run, 2),
                Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, (RunWaitingReason?)null, true)));
            AssertNotRun(RunFinIssue(run, 2), Line(RunFinCheck.K6), Line(RunFinCheck.K7), "T4");
            Assert.That(
                RunFinOutcome(run, 3),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.MUST_TEST_SCREEN, false)));
            Assert.That(
                RunFinOutcome(run, 4),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.EVIDENCE, (RunWaitingReason?)null, true)));
            Assert.That(
                RunFinOutcome(run, 5),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.FAILED, false)));
            Assert.That(
                RunFinOutcome(run, 8),
                Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, (RunWaitingReason?)null, true)));
            Assert.That(
                byTheRun.Select(history => (history[0].Result, history[0].Checked, history[0].ByRun, history[0].RunId, history[0].RunNumber)),
                Is.EqualTo(new (TestVerdictResult, CheckedSurface?, bool, Guid?, int?)[]
                {
                    (TestVerdictResult.PASS, CheckedSurface.SCREEN, true, run.Id, 1),
                    (TestVerdictResult.NOT_TESTED, null, true, run.Id, 1),
                    (TestVerdictResult.PASS, CheckedSurface.EVIDENCE, true, run.Id, 1),
                    (TestVerdictResult.NOT_TESTED, null, true, run.Id, 1),
                }));
            Assert.That(byTheRun.Select(history => history[0].RecordedBy.Id), Is.All.EqualTo(World.Member.Id));
            Assert.That(
                (apiOnly[0].Result, apiOnly[0].Checked, apiOnly[0].ByRun, apiOnly[0].RunId, apiOnly[0].RunNumber),
                Is.EqualTo((TestVerdictResult.PASS, (CheckedSurface?)CheckedSurface.API_ONLY, true, (Guid?)apiRun.Id, (int?)2)));
            Assert.That(mustTest, Is.Empty);
            Assert.That(failed, Is.Empty);
            Assert.That(statuses, Is.EqualTo(new[] { "Done", "Done", "Done" }), "the recorded pass moved DPT-1; a wait moves nothing");
        });
    }

    /// <summary>TC-RB-025 and 035 (recording row 5; D17).</summary>
    [Test, Category("AC11"), Category("TP-043")]
    public async Task Should_WaitAndMoveNothing_When_AnIssueFailed()
    {
        var run = await RunFinRunAsync(RunFinSaw.Failed("T1"), RunFinSaw.PassedApi("T2"));
        var whileWaiting = await RunFinVerdictsAsync(1);
        var statusWhileWaiting = await RunFinStatusAsync(1);
        await RunFinRecordAsync(1, "FAIL", "SCREEN", "no second approver", run.Id);
        var recorded = await RunFinVerdictsAsync(1);
        var statusAfter = await RunFinStatusAsync(1);
        var answered = await RunFinReadAsync(run.Id);
        await RunFinRecordAsync(9, "FAIL", "SCREEN", "seen");
        await RunFinDoneAgainAsync(9);
        var retest = await RunFinRunAsync(RunFinSaw.Failed("T9"));
        var retestVerdicts = await RunFinVerdictsAsync(9);
        var retestStatus = await RunFinStatusAsync(9);

        Assert.That(recorded, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(
                RunFinOutcome(run, 1),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.FAILED, false)));
            Assert.That(RunFinIssue(run, 1).Resolved, Is.False);
            Assert.That(whileWaiting, Is.Empty);
            Assert.That(statusWhileWaiting, Is.EqualTo("Done"), "no status move");
            Assert.That(
                (recorded[0].Result, recorded[0].Checked, recorded[0].ByRun, recorded[0].RunId, recorded[0].RunNumber),
                Is.EqualTo((TestVerdictResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, false, (Guid?)run.Id, (int?)1)));
            Assert.That(statusAfter, Is.EqualTo("Working"), "a person's failure moves the card as any other");
            Assert.That(RunFinIssue(answered, 1).Resolved, Is.True);
            Assert.That(
                RunFinOutcome(retest, 9),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.FAILED, false)),
                "a re-test that fails again is not lost");
            Assert.That(
                retestVerdicts.Select(verdict => (verdict.Result, verdict.ByRun)),
                Is.EqualTo(new[] { (TestVerdictResult.FAIL, false) }),
                "only the old failure");
            Assert.That(retestStatus, Is.EqualTo("Done"));
        });
    }

    /// <summary>TC-RB-026 (recording row 4).</summary>
    [Test, Category("AC12"), Category("TP-044")]
    public async Task Should_WaitForAScreenCheck_When_AMustTestIssueHasAScreen()
    {
        var passed = await RunFinRunAsync(RunFinSaw.Passed("T5"));
        var notTested = await RunFinRunAsync(
            RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop[3], "NOT_TESTED", "no data")]));
        var failed = await RunFinRunAsync(RunFinSaw.Failed("T5"));
        var verdicts = await RunFinVerdictsAsync(3);
        var status = await RunFinStatusAsync(3);

        var mustTest = (RunWaitingReason?)RunWaitingReason.MUST_TEST_SCREEN;
        Assert.Multiple(() =>
        {
            Assert.That(RunFinOutcome(passed, 3), Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, mustTest, false)));
            Assert.That(RunFinOutcome(notTested, 3), Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, mustTest, false)));
            Assert.That(RunFinOutcome(failed, 3), Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, mustTest, false)));
            Assert.That(verdicts, Is.Empty);
            Assert.That(status, Is.EqualTo("Done"));
        });
    }

    /// <summary>TC-RB-027, <c>W-HS</c>.</summary>
    [Test, Category("AC12"), Category("TP-045")]
    public async Task Should_HoldAMustTestIssueOnlyWhileItHasAScreen_When_NoScreenShowsItOrItIsEvidenceOnly()
    {
        foreach (var number in new[] { 4, 5, 8 })
        {
            await Api.Issues(World.Manager.Token).UpdateAsync(Shop[number], VerdictBodies.MustTest(true), Cancellation);
        }

        var proof = RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop[4], "PASS", "CI run 4812 on main passed")]);
        var first = await RunFinRunAsync(proof, RunFinSaw.Passed("T6"), RunFinSaw.PassedApi("T7"), RunFinSaw.PassedApi("T8"));
        var second = await RunFinRunAsync(proof, RunFinSaw.Passed("T7"));
        var third = await RunFinRunAsync(RunFinSaw.FailedApi("T7"));
        var evidence = await RunFinVerdictsAsync(4);
        var noScreen = await RunFinVerdictsAsync(5);
        var noEntry = await RunFinVerdictsAsync(8);

        var mustTest = (RunWaitingReason?)RunWaitingReason.MUST_TEST_SCREEN;
        Assert.Multiple(() =>
        {
            Assert.That(
                RunFinOutcome(first, 4),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.EVIDENCE, mustTest, false)),
                "evidence only, a test used a screen");
            Assert.That(
                RunFinOutcome(first, 5),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.API_ONLY, (RunWaitingReason?)null, true)),
                "no screen shows it, no test used one");
            Assert.That(
                RunFinOutcome(first, 8),
                Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, mustTest, false)),
                "no entry counts as having a screen");
            Assert.That(
                RunFinOutcome(second, 4),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.EVIDENCE, (RunWaitingReason?)null, true)),
                "evidence only, no test used a screen");
            Assert.That(
                RunFinOutcome(second, 5),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, mustTest, false)),
                "no screen shows it, a test used one");
            Assert.That(
                RunFinOutcome(third, 5),
                Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.API_ONLY, (RunWaitingReason?)RunWaitingReason.FAILED, false)));
            Assert.That(
                evidence.Select(verdict => (verdict.Result, verdict.Checked, verdict.RunId)),
                Is.EqualTo(new (TestVerdictResult, CheckedSurface?, Guid?)[] { (TestVerdictResult.PASS, CheckedSurface.EVIDENCE, second.Id) }));
            Assert.That(
                noScreen.Select(verdict => (verdict.Result, verdict.Checked, verdict.RunId)),
                Is.EqualTo(new (TestVerdictResult, CheckedSurface?, Guid?)[] { (TestVerdictResult.PASS, CheckedSurface.API_ONLY, first.Id) }));
            Assert.That(noEntry, Is.Empty);
        });
    }

    /// <summary>TC-RB-028 (recording row 1).</summary>
    [Test, Category("AC13"), Category("TP-046")]
    public async Task Should_WaitBesideAnEarlierFailure_When_ALaterRunPasses()
    {
        var failed = await RunFinRunAsync(RunFinSaw.Failed("T1"));
        var second = await RunFinRunAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"));
        var third = await RunFinRunAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"));
        var failedAgain = await RunFinRunAsync(RunFinSaw.Failed("T1"));
        var fifth = await RunFinRunAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"));
        var first = await RunFinReadAsync(failed.Id);
        var verdicts = await RunFinVerdictsAsync(1);
        var status = await RunFinStatusAsync(1);

        var held = (RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.EARLIER_FAILURE, false);
        var waitsFailed = (RunIssueResult.FAIL, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.FAILED, false);
        Assert.Multiple(() =>
        {
            Assert.That(RunFinOutcome(second, 1), Is.EqualTo(held));
            Assert.That(RunFinOutcome(third, 1), Is.EqualTo(held));
            Assert.That(RunFinOutcome(failedAgain, 1), Is.EqualTo(waitsFailed));
            Assert.That(RunFinOutcome(fifth, 1), Is.EqualTo(held));
            Assert.That(RunFinOutcome(first, 1), Is.EqualTo(waitsFailed), "the first run keeps its row");
            Assert.That(verdicts, Is.Empty);
            Assert.That(status, Is.EqualTo("Done"));
        });
    }

    /// <summary>TC-RB-030, <c>W-R2</c> (recording row 2).</summary>
    [Test, Category("AC13"), Category("TP-047")]
    public async Task Should_RecordNothing_When_TheIssueAlreadyReadsTheResult()
    {
        var byRunFirst = await RunFinRunAsync(RunFinSaw.PassedApi("T9"));
        var byRunAgain = await RunFinRunAsync(RunFinSaw.PassedApi("T9"));
        var afterTheSameSurface = await RunFinVerdictsAsync(9);
        var onScreen = await RunFinRunAsync(RunFinSaw.Passed("T9"));
        var afterAnotherSurface = await RunFinVerdictsAsync(9);
        await RunFinRecordAsync(1, "PASS", "SCREEN", null);
        await RunFinRecordAsync(3, "PASS", "SCREEN", null);
        var overAPerson = await RunFinRunAsync(RunFinSaw.PassedApi("T1"), RunFinSaw.PassedApi("T2"), RunFinSaw.Passed("T5"));
        var personOnly = await RunFinVerdictsAsync(1);
        var mustTest = await RunFinVerdictsAsync(3);

        Assert.Multiple(() =>
        {
            Assert.That(RunFinIssue(byRunFirst, 9).Recorded, Is.True);
            Assert.That(
                RunFinOutcome(byRunAgain, 9),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.API_ONLY, (RunWaitingReason?)null, false)));
            Assert.That(afterTheSameSurface, Has.Count.EqualTo(1));
            Assert.That(RunFinIssue(onScreen, 9).Recorded, Is.True, "another surface is recorded again");
            Assert.That(
                afterAnotherSurface.Select(verdict => (verdict.Checked, verdict.RunId, verdict.RunNumber)),
                Is.EqualTo(new (CheckedSurface?, Guid?, int?)[]
                {
                    (CheckedSurface.SCREEN, onScreen.Id, 3),
                    (CheckedSurface.API_ONLY, byRunFirst.Id, 1),
                }));
            Assert.That(
                RunFinOutcome(overAPerson, 1),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.API_ONLY, (RunWaitingReason?)null, false)));
            Assert.That(
                RunFinOutcome(overAPerson, 3),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)null, false)),
                "a must-test issue that already reads passed does not wait");
            Assert.That(
                personOnly.Select(verdict => (verdict.Checked, verdict.ByRun)),
                Is.EqualTo(new (CheckedSurface?, bool)[] { (CheckedSurface.SCREEN, false) }));
            Assert.That(mustTest.Select(verdict => verdict.ByRun), Is.EqualTo(new[] { false }));
        });
    }

    /// <summary>TC-RB-031, <c>W-R3</c> (recording row 3).</summary>
    [Test, Category("AC15"), Category("TP-048")]
    public async Task Should_KeepTheVerdict_When_ALaterRunReadsTheIssueNotTested()
    {
        var recording = await RunFinRunAsync(RunFinSaw.Passed("T3"), RunFinSaw.Passed("T4"));
        await RunFinRecordAsync(1, "PASS", "SCREEN", null);
        var partial = await RunFinRunAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T3"));
        var ofAPerson = await RunFinVerdictsAsync(1);
        var ofARun = await RunFinVerdictsAsync(2);

        var nothing = (RunIssueResult.NOT_TESTED, (CheckedSurface?)null, (RunWaitingReason?)null, false);
        Assert.Multiple(() =>
        {
            Assert.That(RunFinOutcome(partial, 1), Is.EqualTo(nothing));
            Assert.That(RunFinOutcome(partial, 2), Is.EqualTo(nothing));
            Assert.That(
                ofAPerson.Select(verdict => (verdict.Result, verdict.ByRun)),
                Is.EqualTo(new[] { (TestVerdictResult.PASS, false) }));
            Assert.That(
                ofARun.Select(verdict => (verdict.Result, verdict.RunId)),
                Is.EqualTo(new (TestVerdictResult, Guid?)[] { (TestVerdictResult.PASS, recording.Id) }));
        });
    }

    /// <summary>TC-RB-032, <c>W-R6</c> (recording row 6).</summary>
    [Test, Category("AC13"), Category("TP-049")]
    public async Task Should_Wait_When_AFailureSeenOnScreenIsRetestedOnlyThroughTheApi()
    {
        await RunFinRecordAsync(1, "FAIL", "SCREEN", "seen");
        await RunFinDoneAgainAsync(1);

        var run = await RunFinRunAsync(RunFinSaw.PassedApi("T1"), RunFinSaw.PassedApi("T2"));
        var verdicts = await RunFinVerdictsAsync(1);
        var status = await RunFinStatusAsync(1);

        Assert.Multiple(() =>
        {
            Assert.That(
                RunFinOutcome(run, 1),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.API_ONLY, (RunWaitingReason?)RunWaitingReason.SCREEN_RETEST, false)));
            Assert.That(
                verdicts.Select(verdict => (verdict.Result, verdict.ByRun)),
                Is.EqualTo(new[] { (TestVerdictResult.FAIL, false) }));
            Assert.That(status, Is.EqualTo("Done"));
        });
    }

    /// <summary>TC-RB-033, <c>W-R7</c> (recording row 7).</summary>
    [Test, Category("AC13"), Category("TP-050")]
    public async Task Should_RecordThePass_When_AReTestLooksAtNoLessThanTheFailureDid()
    {
        await RunFinRecordAsync(1, "FAIL", "SCREEN", "seen");
        await RunFinRecordAsync(9, "FAIL", "API_ONLY", "seen");
        await RunFinRecordAsync(2, "FAIL", "API_ONLY", "seen");
        foreach (var number in new[] { 1, 9, 2 })
        {
            await RunFinDoneAgainAsync(number);
        }

        var run = await RunFinRunAsync(
            RunFinSaw.Passed("T1"),
            RunFinSaw.Passed("T2"),
            RunFinSaw.PassedApi("T9"),
            RunFinSaw.Passed("T3"),
            RunFinSaw.Passed("T4"));
        var histories = new[] { await RunFinVerdictsAsync(1), await RunFinVerdictsAsync(9), await RunFinVerdictsAsync(2) };

        var screen = (RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)null, true);
        Assert.Multiple(() =>
        {
            Assert.That(RunFinOutcome(run, 1), Is.EqualTo(screen), "failed on screen, passed on screen");
            Assert.That(
                RunFinOutcome(run, 9),
                Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.API_ONLY, (RunWaitingReason?)null, true)),
                "failed through the API, passed through the API");
            Assert.That(RunFinOutcome(run, 2), Is.EqualTo(screen), "failed through the API, passed on screen");
            Assert.That(
                histories.Select(history => (history[0].Result, history[0].ByRun)),
                Is.All.EqualTo((TestVerdictResult.PASS, true)));
        });
    }

    /// <summary>TC-RB-034 and 067, <c>W-R8</c> (recording row 8).</summary>
    [Test, Category("AC13"), Category("TP-051")]
    public async Task Should_WaitAndLeaveThePersonsWord_When_APassIsAgainstTheirFailedOrNotTested()
    {
        await RunFinRecordAsync(1, "FAIL", "SCREEN", "seen");
        await RunFinRecordAsync(9, "NOT_TESTED", null, "no card");
        var running = await RunFinReportAsync(
            RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"), RunFinSaw.Passed("T9"), RunFinSaw.Passed("T3"), RunFinSaw.Passed("T4"));
        await RunFinRecordAsync(2, "FAIL", "SCREEN", "recorded while the run was going", by: World.Manager);

        var run = await RunFinFinishAsync(running);
        var histories = new[] { await RunFinVerdictsAsync(1), await RunFinVerdictsAsync(9), await RunFinVerdictsAsync(2) };
        var statuses = new[] { await RunFinStatusAsync(1), await RunFinStatusAsync(9), await RunFinStatusAsync(2) };

        var held = (RunIssueResult.PASS, (CheckedSurface?)CheckedSurface.SCREEN, (RunWaitingReason?)RunWaitingReason.PERSON_VERDICT, false);
        Assert.Multiple(() =>
        {
            Assert.That(RunFinOutcome(run, 1), Is.EqualTo(held));
            Assert.That(RunFinOutcome(run, 9), Is.EqualTo(held));
            Assert.That(RunFinOutcome(run, 2), Is.EqualTo(held));
            Assert.That(histories.Select(history => history.Count), Is.All.EqualTo(1));
            Assert.That(
                histories.Select(history => (history[0].Result, history[0].ByRun)),
                Is.EqualTo(new[]
                {
                    (TestVerdictResult.FAIL, false), (TestVerdictResult.NOT_TESTED, false), (TestVerdictResult.FAIL, false),
                }));
            Assert.That(statuses, Is.EqualTo(new[] { "Working", "Done", "Working" }));
        });
    }

    /// <summary>TC-RB-029 and 036: a failure that waited as must-test, and a wait a person answers or clears.</summary>
    [Test, Category("AC13"), Category("TP-052")]
    public async Task Should_HoldLaterPassesUntilAPersonRecordsOrClears_When_AnEarlierRunFailed()
    {
        var mustTestFailed = await RunFinRunAsync(RunFinSaw.Failed("T5"));
        var firstPass = await RunFinRunAsync(RunFinSaw.Passed("T5"));
        var secondPass = await RunFinRunAsync(RunFinSaw.Passed("T5"));
        var failedAgain = await RunFinRunAsync(RunFinSaw.Failed("T5"));
        var mustTestVerdicts = await RunFinVerdictsAsync(3);
        await RunFinRecordAsync(3, "PASS", "SCREEN", null);
        var afterARecord = await RunFinRunAsync(RunFinSaw.Passed("T5"));
        await RunFinRecordAsync(1, "PASS", "SCREEN", null);
        var failed = await RunFinRunAsync(RunFinSaw.Failed("T1"));
        await RunFinClearAsync(1);
        var afterAClear = await RunFinRunAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"));
        var cleared = await RunFinVerdictsAsync(1);

        var screen = (CheckedSurface?)CheckedSurface.SCREEN;
        var held = (RunIssueResult.PASS, screen, (RunWaitingReason?)RunWaitingReason.EARLIER_FAILURE, false);
        var mustTest = (RunIssueResult.FAIL, screen, (RunWaitingReason?)RunWaitingReason.MUST_TEST_SCREEN, false);
        Assert.Multiple(() =>
        {
            Assert.That(RunFinOutcome(mustTestFailed, 3), Is.EqualTo(mustTest));
            Assert.That(RunFinOutcome(firstPass, 3), Is.EqualTo(held), "the first row wins: not MUST_TEST_SCREEN");
            Assert.That(RunFinOutcome(secondPass, 3), Is.EqualTo(held));
            Assert.That(RunFinOutcome(failedAgain, 3), Is.EqualTo(mustTest), "a further failure waits as a failure");
            Assert.That(mustTestVerdicts, Is.Empty);
            Assert.That(
                RunFinOutcome(afterARecord, 3),
                Is.EqualTo((RunIssueResult.PASS, screen, (RunWaitingReason?)null, false)),
                "a person answered: it already reads passed");
            Assert.That(RunFinIssue(failed, 1).Waiting, Is.EqualTo(RunWaitingReason.FAILED));
            Assert.That(
                RunFinOutcome(afterAClear, 1),
                Is.EqualTo((RunIssueResult.PASS, screen, (RunWaitingReason?)null, true)),
                "a clear is an answer");
            Assert.That(
                cleared.Select(verdict => (verdict.Result, verdict.ByRun)),
                Is.EqualTo(new[]
                {
                    (TestVerdictResult.PASS, true), (TestVerdictResult.CLEARED, false), (TestVerdictResult.PASS, false),
                }));
        });
    }

    /// <summary>TC-RB-085.</summary>
    [Test, Category("AC14"), Category("TP-053")]
    public async Task Should_RefuseARunThatIsNotTheIssues_When_APersonRecordsWithARunId()
    {
        var elsewhere = await RunOfTheNextReleaseAsync();
        var reporting = await RunFinRunAsync(RunFinSaw.Failed("T7"));
        var withoutTheIssue = await RunFinRunAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"));
        var abandoned = await RunFinReportAsync(RunFinSaw.Failed("T7"));
        var running = await RunFinReportAsync(RunFinSaw.Failed("T7"));

        var refusals = new List<RestResponse>();
        foreach (var runId in new[] { elsewhere, withoutTheIssue.Id, running, abandoned, Ids.NewId() })
        {
            var body = VerdictBodies.Of("FAIL", "SCREEN", "seen", null).With("runId", runId);
            refusals.Add(await MemberVerdicts.RecordRawAsync(Release, Shop[5], body, Cancellation));
        }

        var noSurface = await MemberVerdicts.RecordRawAsync(
            Release, Shop[5], VerdictBodies.Of("FAIL", null, "seen", null).With("runId", reporting.Id), Cancellation);
        var afterRefusals = await RunFinVerdictsAsync(5);
        await RunFinRecordAsync(5, "FAIL", "SCREEN", "seen", reporting.Id);
        var recorded = await RunFinVerdictsAsync(5);

        Assert.Multiple(() =>
        {
            foreach (var refusal in refusals)
            {
                AssertProblem(refusal, HttpStatusCode.UnprocessableEntity, "not-the-issues-run");
            }

            Assert.That(noSurface.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), noSurface.Content);
            Assert.That(afterRefusals, Is.Empty);
            Assert.That(
                recorded.Select(verdict => (verdict.RunId, verdict.RunNumber, verdict.ByRun, verdict.RecordedBy.Id)),
                Is.EqualTo(new (Guid?, int?, bool, Guid)[] { (reporting.Id, 1, false, World.Member.Id) }));
        });
    }

    /// <summary>TC-RB-051.</summary>
    [Test, Category("AC15"), Category("TP-054")]
    public async Task Should_KeepTheFirstRunAsItWas_When_ASecondRunIsFinished()
    {
        var first = await RunFinReferenceRunAsync();
        var verdictsBefore = await VerdictIdsAsync();

        var second = await RunFinRunAsync(RunFinSaw.NotRun("T1", "no card"));
        var firstAfter = await RunFinReadAsync(first.Id);
        var verdictsAfter = await VerdictIdsAsync();
        var listed = await Starter.ListAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ResultsOf(firstAfter), Is.EqualTo(ResultsOf(first)));
            Assert.That(IssuesOf(firstAfter), Is.EquivalentTo(IssuesOf(first)));
            Assert.That(AssumptionsOf(firstAfter), Is.EquivalentTo(AssumptionsOf(first)));
            Assert.That(verdictsAfter, Is.EqualTo(verdictsBefore));
            Assert.That(
                RunFinOutcome(second, 1),
                Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, (RunWaitingReason?)null, false)));
            Assert.That(
                listed.Select(run => (run.Id, run.Number, run.Status)),
                Is.EqualTo(new[] { (second.Id, 2, RunbookRunStatus.FINISHED), (first.Id, 1, RunbookRunStatus.FINISHED) }));
        });
    }

    /// <summary>TC-RB-006 and 046.</summary>
    [Test, Category("AC16"), Category("TP-055")]
    public async Task Should_LetOnlyASignedInPersonConfirmAnAssumption_When_TheRunIsFinished()
    {
        var run = await RunFinReferenceRunAsync();
        var refund = run.Assumptions.Single(one => one.IssueKey == Shop[1]);
        var browser = run.Assumptions.Single(one => one.IssueKey is null);
        var verdictsBefore = await VerdictIdsAsync();

        var byAssistant = await Starter.ConfirmRawAsync(Release, run.Id, refund.Id, RunFinBodies.Confirmation(), Cancellation);
        var byCi = await RunsAs(World.Ci).ConfirmRawAsync(Release, run.Id, refund.Id, RunFinBodies.Confirmation(), Cancellation);
        var tooLong = await RunsAs(World.Member).ConfirmRawAsync(
            Release, run.Id, refund.Id, RunFinBodies.Confirmation(new string('a', 501)), Cancellation);
        var unconfirmed = await RunFinReadAsync(run.Id);
        await RunsAs(World.Manager).ConfirmAsync(Release, run.Id, refund.Id, RunFinBodies.Confirmation(), Cancellation);
        await RunsAs(World.Member).ConfirmAsync(
            Release, run.Id, browser.Id, RunFinBodies.Confirmation("Firefox is the browser the team supports."), Cancellation);
        var confirmed = await RunFinReadAsync(run.Id);
        var audited = await Access.AuditRowsAsync(World.Company, "release.run_assumption_confirmed", Cancellation);
        await RunsAs(World.Member).ConfirmAsync(
            Release, run.Id, refund.Id, RunFinBodies.Confirmation("One approver is not enough."), Cancellation);
        var replaced = await RunFinReadAsync(run.Id);
        var verdictsAfter = await VerdictIdsAsync();
        await RunFinCloseAsync();
        var onClosed = await RunsAs(World.Member).ConfirmRawAsync(
            Release, run.Id, browser.Id, RunFinBodies.Confirmation(), Cancellation);

        Assert.That(verdictsBefore[0], Is.Not.Empty, "DPT-1's pass was recorded before anybody confirmed");
        Assert.Multiple(() =>
        {
            AssertProblem(byAssistant, HttpStatusCode.Forbidden, "person-required");
            Assert.That(byCi.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byCi.Content);
            Assert.That(tooLong.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), tooLong.Content);
            Assert.That(unconfirmed.Assumptions.Select(one => one.ConfirmedAt), Is.All.Null);
            var first = confirmed.Assumptions.Single(one => one.Id == refund.Id);
            var second = confirmed.Assumptions.Single(one => one.Id == browser.Id);
            Assert.That((first.ConfirmedBy?.Id, first.Correction), Is.EqualTo(((Guid?)World.Manager.Id, (string?)null)));
            Assert.That(first.ConfirmedAt, Is.EqualTo(TargetNow).Within(TimeSpan.FromSeconds(1)));
            Assert.That(
                (second.Assumed, second.ConfirmedBy?.Id, second.Correction),
                Is.EqualTo(("Chrome", (Guid?)World.Member.Id, (string?)"Firefox is the browser the team supports.")));
            Assert.That(second.ConfirmedAt, Is.EqualTo(TargetNow).Within(TimeSpan.FromSeconds(1)));
            Assert.That(audited, Has.Count.EqualTo(2));
            var ruled = replaced.Assumptions.Single(one => one.Id == refund.Id);
            Assert.That(
                (ruled.ConfirmedBy?.Id, ruled.Correction),
                Is.EqualTo(((Guid?)World.Member.Id, (string?)"One approver is not enough.")),
                "saving again replaces both");
            Assert.That(verdictsAfter, Is.EqualTo(verdictsBefore), "a confirmation changes no verdict");
            AssertProblem(onClosed, HttpStatusCode.UnprocessableEntity, "release-frozen");
        });
    }

    /// <summary>TC-RB-043, and the finish half of TC-RB-042.</summary>
    [Test, Category("AC18"), Category("TP-056")]
    public async Task Should_NeverChangeAFinishedRun_When_ItIsReportedOrFinishedAgain()
    {
        var finished = await RunFinReferenceRunAsync();
        var verdictsBefore = await VerdictIdsAsync();
        var test = Shop.Tests["T1"];
        var result = RunFinBodies.Result(RunFinSaw.Failed("T1"));

        var lateResult = await Starter.ResultRawAsync(Release, finished.Id, test, result, Cancellation);
        var secondFinish = await Starter.FinishRawAsync(Release, finished.Id, RunFinBodies.Finish(), Cancellation);
        var abandoned = await RunFinStartAsync();
        var open = await RunFinReportAsync(RunFinSaw.Passed("T1"), RunFinSaw.Passed("T2"));
        var abandonedFinish = await Starter.FinishRawAsync(Release, abandoned.Id, RunFinBodies.Finish(), Cancellation);
        var finishedAfter = await RunFinReadAsync(finished.Id);
        var verdictsAfter = await VerdictIdsAsync();
        await RunFinCloseAsync();
        var closedFinish = await Starter.FinishRawAsync(Release, open, RunFinBodies.Finish(), Cancellation);
        var closedRun = await RunFinReadAsync(open);

        Assert.Multiple(() =>
        {
            AssertProblem(lateResult, HttpStatusCode.Conflict, "run-finished");
            AssertProblem(secondFinish, HttpStatusCode.Conflict, "run-finished");
            AssertProblem(abandonedFinish, HttpStatusCode.Conflict, "run-finished");
            Assert.That(finishedAfter.Status, Is.EqualTo(RunbookRunStatus.FINISHED), "a new start leaves it finished");
            Assert.That(ResultsOf(finishedAfter), Is.EqualTo(ResultsOf(finished)));
            Assert.That(IssuesOf(finishedAfter), Is.EquivalentTo(IssuesOf(finished)));
            Assert.That(verdictsAfter, Is.EqualTo(verdictsBefore));
            AssertProblem(closedFinish, HttpStatusCode.UnprocessableEntity, "release-frozen");
            Assert.That((closedRun.Status, closedRun.Issues.Count), Is.EqualTo((RunbookRunStatus.ABANDONED, 0)));
        });
    }

    /// <summary>TC-RB-045 (D14).</summary>
    [Test, Category("AC17"), Category("AC11"), Category("TP-057")]
    public async Task Should_LetOnlyTheStarterAndTheirOwnAssistantFinish_When_SomebodyElseOrTheProductsAiTries()
    {
        var session = RunsAs(World.Member);
        var run = await session.StartAsync(Release, RunFinBodies.Start(Payments, 1), Cancellation);
        await session.ResultAsync(Release, run.Id, Shop.Tests["T1"], RunFinBodies.Result(RunFinSaw.Passed("T1")), Cancellation);
        await session.ResultAsync(Release, run.Id, Shop.Tests["T2"], RunFinBodies.Result(RunFinSaw.Passed("T2")), Cancellation);
        var inApp = await ProductAiAsync("milo-in-app", "IN_APP_ASSISTANT");
        var serverAgent = await ProductAiAsync("milo-server-agent", "SERVER_AGENT");
        var other = await Seed.TrackerMemberAsync(World.Company, "Nils Neighbour", RoleIds.Member, [World.Project], Cancellation);
        var otherMember = new RunFinClient(Api, await IssuedSessionAsync(other, World.Company));

        var byCi = await RunsAs(World.Ci).FinishRawAsync(Release, run.Id, RunFinBodies.Finish(), Cancellation);
        var byInApp = await inApp.FinishRawAsync(Release, run.Id, RunFinBodies.Finish(), Cancellation);
        var byServerAgent = await serverAgent.FinishRawAsync(Release, run.Id, RunFinBodies.Finish(), Cancellation);
        var byOtherMember = await otherMember.FinishRawAsync(Release, run.Id, RunFinBodies.Finish(), Cancellation);
        var byManager = await RunsAs(World.Manager).FinishRawAsync(Release, run.Id, RunFinBodies.Finish(), Cancellation);
        var verdictByToken = await VerdictsAs(World.MemberAssistant).RecordRawAsync(
            Release, Shop[1], VerdictBodies.Passed(), Cancellation);
        var stillRunning = await RunFinReadAsync(run.Id);
        var verdictsBefore = await RunFinVerdictsAsync(1);
        var byTheirAssistant = await RunFinFinishAsync(run.Id);
        var verdictsAfter = await RunFinVerdictsAsync(1);

        Assert.Multiple(() =>
        {
            Assert.That(byCi.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byCi.Content);
            AssertProblem(byInApp, HttpStatusCode.Forbidden, "assistant-not-allowed");
            AssertProblem(byServerAgent, HttpStatusCode.Forbidden, "assistant-not-allowed");
            Assert.That(byOtherMember.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byOtherMember.Content);
            Assert.That(byManager.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byManager.Content);
            AssertProblem(verdictByToken, HttpStatusCode.Forbidden, "person-required");
            Assert.That((stillRunning.Status, stillRunning.Issues.Count), Is.EqualTo((RunbookRunStatus.RUNNING, 0)));
            Assert.That(verdictsBefore, Is.Empty);
            Assert.That(byTheirAssistant.Status, Is.EqualTo(RunbookRunStatus.FINISHED));
            Assert.That(
                verdictsAfter.Select(verdict => (verdict.Result, verdict.ByRun, verdict.RecordedBy.Id)),
                Is.EqualTo(new[] { (TestVerdictResult.PASS, true, World.Member.Id) }));
        });
    }

    /// <summary>A check line as <c>notRun</c> names it, its closing punctuation left aside.</summary>
    private static string Line(RunFinCheck check) => check.Text.TrimEnd('.');

    private static void AssertNotRun(RunIssue issue, params string[] expected) =>
        Assert.That(issue.NotRun.Select(entry => entry.TrimEnd('.')), Is.EquivalentTo(expected), $"{issue.Key} notRun");

    private static List<(string Key, RunResultOutcome Outcome, RunSurface? Checked, string Observed, Guid RevisionId)> ResultsOf(
        RunbookRun run) =>
        run.Results.Select(result => (result.Key, result.Outcome, result.Checked, result.Observed, result.RevisionId)).ToList();

    private static List<(string Key, RunIssueResult Result, CheckedSurface? Checked, RunWaitingReason? Waiting, bool Recorded, bool Resolved)>
        IssuesOf(RunbookRun run) =>
        run.Issues
            .Select(issue => (issue.Key, issue.Result, issue.Checked, issue.Waiting, issue.Recorded, issue.Resolved))
            .ToList();

    private static List<(Guid Id, string Assumed, Guid? ConfirmedBy, string? Correction)> AssumptionsOf(RunbookRun run) =>
        run.Assumptions.Select(one => (one.Id, one.Assumed, one.ConfirmedBy?.Id, one.Correction)).ToList();

    /// <summary>The verdict ids of <c>DPT-1</c>, <c>2</c>, <c>4</c>, <c>8</c> and <c>5</c>, one comma-separated line each, newest first.</summary>
    private async Task<string[]> VerdictIdsAsync()
    {
        var lines = new List<string>();
        foreach (var number in new[] { 1, 2, 4, 8, 5 })
        {
            lines.Add(string.Join(',', (await RunFinVerdictsAsync(number)).Select(verdict => verdict.Id)));
        }

        return [.. lines];
    }

    private Task<RestResponse> FinishNotTestedRawAsync(Guid runId, string key) =>
        Starter.FinishRawAsync(
            Release, runId, RunFinBodies.Finish(issues: [RunFinBodies.Issue(key, "NOT_TESTED", "no data")]), Cancellation);

    /// <summary>A finished run of the next Backend release, <c>2.5.0</c>, cut with one issue of its own.</summary>
    private async Task<Guid> RunOfTheNextReleaseAsync()
    {
        var key = await FileAsync("Task", "Partial refund", Payments);
        await InAsync(key, new StackIds(Backend.Stack, Shop.NextRelease));
        await DoneAsync(key);
        await CutAsync(Shop.NextRelease);
        var run = await Starter.StartAsync(Shop.NextRelease, RunFinBodies.Start(Payments, 1), Cancellation);
        await Starter.FinishAsync(
            Shop.NextRelease,
            run.Id,
            RunFinBodies.Finish(issues: [RunFinBodies.Issue(key, "NOT_TESTED", "no data")]),
            Cancellation);
        await RunFinLetTimePassAsync();
        return run.Id;
    }

    /// <summary>
    /// An assistant token of the Member whose purpose is set by SQL to one of the product's own AI (test plan 045 §8): no operation
    /// mints one a test can hold.
    /// </summary>
    private async Task<RunFinClient> ProductAiAsync(string name, string purpose)
    {
        var connected = await Api.Assistants(World.Member.Token).ConnectAsync(
            new AssistantInput(name, World.Project), HttpStatusCode.Created, Cancellation);
        await using var transaction = await CompanyTransaction.BeginAsync(Suite.OwnerConnectionString, World.Company, Cancellation);
        var changed = await transaction.ExecuteAsync(
            "UPDATE api_token SET purpose = @purpose WHERE name = @name", Cancellation, ("purpose", purpose), ("name", name));
        await transaction.CommitAsync(Cancellation);
        Assert.That(changed, Is.EqualTo(1), $"the purpose of {name}");
        return new RunFinClient(Api, connected.Secret);
    }
}
