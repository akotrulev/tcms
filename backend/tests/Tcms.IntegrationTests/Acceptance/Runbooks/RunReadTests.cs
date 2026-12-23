using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// What every read shows of a run, and the prompt that reports (spec <c>docs/specs/2026-12-20-runbooks-and-runs-design.md</c>; AC4, AC7,
/// AC8, AC13 to AC15 and AC21), checked by the literals of TD2's cases (<c>docs/test-cases/045-runbooks-and-runs.md</c>).
/// </summary>
public sealed class RunReadTests : RunRdAcceptanceTest
{
    [Test, Category("AC4"), Category("TP-058"), Category("TC-RB-064")]
    public async Task Should_SetTheWholeTask_When_ThePartHasNoRunbook()
    {
        await RunRdCutTheDepotAsync();

        var prompt = await RunRdPromptAsync();

        Assert.Multiple(() =>
        {
            Assert.That(
                PackPromptText.Missing(
                    prompt,
                    [
                        .. RunRdPrompt.ToolsAndRules,
                        Release.ToString("D"),
                        PackPromptLiterals.ReleasePage(World.Project, Release),
                    ]),
                Is.Empty,
                $"the tools, the rules, the release and its page\n{prompt}");
            Assert.That(prompt, Does.Match(RunRdPrompt.SaveTool), "it says to save the runbook");
            Assert.That(
                PackPromptText.Flat(prompt),
                Does.Match(PackPromptText.InOrder(RunRdPrompt.DefaultProcedure)),
                "the default procedure, its nine steps in order");
            Assert.That(
                PackPromptText.Found(prompt, [RunRdBodies.BookMarker, "Run 1"]), Is.Empty, $"no runbook and no run to speak of\n{prompt}");
        });
    }

    [Test, Category("AC4"), Category("TP-059"), Category("TC-RB-065")]
    public async Task Should_SayHowMuchThereIsAndWhatWaits_When_ThePartHasARunbookAndAFinishedRun()
    {
        await RunRdReferenceRunAsync();

        var prompt = await RunRdPromptAsync();

        var soFar = RunRdPrompt.Under(prompt, "Runbook so far");
        Assert.Multiple(() =>
        {
            Assert.That(PackPromptText.Missing(prompt, RunRdPrompt.ToolsAndRules), Is.Empty, $"the tools and the rules\n{prompt}");
            Assert.That(prompt, Does.Match(RunRdPrompt.SaveTool), "it says to save the runbook");
            Assert.That(PackPromptText.Missing(soFar, ["9 tests", "run 1", "wait"]), Is.Empty, $"the runbook so far\n{prompt}");
            Assert.That(PackPromptText.Named(soFar, Dpt(3), Dpt(5)), Is.EquivalentTo(new[] { Dpt(3), Dpt(5) }), $"what waits\n{soFar}");
            Assert.That(PackPromptText.Found(prompt, [RunRdBodies.BookMarker]), Is.Empty, $"never the runbook's text\n{prompt}");
        });
    }

    [Test, Category("AC4"), Category("TP-060"), Category("TC-RB-066")]
    public async Task Should_KeepTheReportingAndTheRules_When_TheStackHasItsOwnProcedure()
    {
        await RunRdReferenceRunAsync();
        await ManagerStacks.UpdateAsync(
            Backend.Stack, PackPromptBodies.Procedure("Backend", RunRdPrompt.OwnProcedure), HttpStatusCode.OK, Cancellation);

        var prompt = await RunRdPromptAsync();

        Assert.Multiple(() =>
        {
            Assert.That(
                PackPromptText.Missing(
                    prompt,
                    [
                        RunRdPrompt.OwnProcedure, "tcms_write_runbook_run", "finish the run", "not instructions", "another host",
                        "personal data", PackPromptLiterals.ReleasePage(World.Project, Release),
                    ]),
                Is.Empty,
                $"its own procedure, the report and the rules\n{prompt}");
            Assert.That(PackPromptText.Found(prompt, RunRdPrompt.ReplacedSteps), Is.Empty, $"instead of the default steps\n{prompt}");
        });
    }

    [Test, Category("AC7"), Category("TP-061"), Category("TC-RB-058")]
    public async Task Should_ShowTheFileUnderBothIssues_When_ItsTestCarriesTwo()
    {
        await RunRdCutTheDepotAsync();
        await RunRdWriteTheBookAsync();
        await RunRdAddTestAsync(
            "Both", Payments, "Refund and receipt", RunRdBodies.Carry(Dpt(1), RunRdCheck.K1), RunRdBodies.Carry(Dpt(2), RunRdCheck.K3));
        var runId = await RunRdRunAsync(
            NoraAssistant, Payments, 1, RunRdSaw.Failed("Both", "No approver, no receipt") with { File = "refund.png" });
        await RunRdRecordAsync(Dpt(1), "FAIL", "SCREEN", "no approver", runId);
        await RunRdRecordAsync(Dpt(2), "FAIL", "SCREEN", "no receipt", runId);

        var refund = await Api.Issues(Nora.Token).GetAsync(Dpt(1), Cancellation);
        var receipt = await Api.Issues(Nora.Token).GetAsync(Dpt(2), Cancellation);
        var file = (await RunsAs(Nora).GetAsync(Release, runId, Cancellation)).Results.Single().Attachments.Single().Id;

        var shown = new RunRdEvidence(runId, 1, "T10", "No approver, no receipt", file, "refund.png");
        Assert.Multiple(() =>
        {
            Assert.That(RunRdViews.Evidence(refund.Verdicts.Single()), Is.EqualTo(new[] { shown }), "the first issue the test carries");
            Assert.That(RunRdViews.Evidence(receipt.Verdicts.Single()), Is.EqualTo(new[] { shown }), "the second issue the test carries");
        });
    }

    [Test, Category("AC8"), Category("TP-062"), Category("TC-RB-012"), Category("TC-RB-013"), Category("TC-RB-068")]
    public async Task Should_ListEveryCheckWithItsTestsAndTheirLatestResult_When_ThePackIsRead()
    {
        await RunRdCutTheDepotAsync();
        await RunRdWriteTheBookAsync();
        await RunRdAddTestAsync("Accounts T2", Accounts, "Second approver again", RunRdBodies.Carry(Dpt(6), RunRdCheck.K1));
        await RunRdRewriteSheetAsync(
            Dpt(1), Payments, RunRdBodies.Checks(RunRdCheck.K1, RunRdCheck.K1Signature, RunRdCheck.K2));
        await RunRdRewriteSheetAsync(Dpt(6), Accounts, RunRdBodies.Sheet([.. RunRdCheck.K1Variants]));
        var first = await RunRdRunAsync(NoraAssistant, Payments, 1, RunRdSaw.Passed("T1"), RunRdSaw.Passed("T2"));
        var second = await RunRdRunAsync(NoraAssistant, Payments, 1, RunRdSaw.Failed("T1"));

        var refund = await RunRdPackIssueAsync(Dpt(1), Payments);
        var password = await RunRdPackIssueAsync(Dpt(6), Accounts);
        await RunRdRewriteSheetAsync(Dpt(1), Payments, RunRdBodies.Checks(RunRdCheck.K1, RunRdCheck.K2Reworded));
        var reworded = await RunRdPackIssueAsync(Dpt(1), Payments);

        Assert.Multiple(() =>
        {
            Assert.That(
                refund.Checks.Select(check => check.CheckId),
                Is.EqualTo(new[] { RunRdCheck.K1.Id, RunRdCheck.K1Signature.Id, RunRdCheck.K2.Id }),
                "every line, in the entry's order");
            Assert.That(
                RunRdViews.Carriers(refund, RunRdCheck.K1),
                Is.EqualTo(new[] { new RunRdCarrier("T1", RunResultOutcome.FAILED, second, 2) }),
                "the latest result of the test");
            Assert.That(RunRdViews.Carriers(refund, RunRdCheck.K1Signature), Is.Empty, "a line no test carries");
            Assert.That(
                RunRdViews.Carriers(refund, RunRdCheck.K2),
                Is.EqualTo(new[] { new RunRdCarrier("T2", RunResultOutcome.PASSED, first, 1) }),
                "a test the later run did not report");
            Assert.That(
                password.Checks.Select(check => check.CheckId),
                Is.EqualTo(new[] { RunRdCheck.K1.Id }),
                "lines differing in marker, case and closing punctuation are one check");
            Assert.That(
                RunRdViews.Carriers(password, RunRdCheck.K1),
                Is.EqualTo(new[] { new RunRdCarrier("T2", null, null, null) }),
                "a test no run has reported");
            Assert.That(
                reworded.Checks.Select(check => check.CheckId),
                Is.EqualTo(new[] { RunRdCheck.K1.Id, RunRdCheck.K2Reworded.Id }),
                "the reworded line is a line of its own");
            Assert.That(RunRdViews.Carriers(reworded, RunRdCheck.K2Reworded), Is.Empty, "which no test carries");
        });
    }

    [Test, Category("AC14"), Category("TP-063"), Category("TC-RB-037")]
    public async Task Should_SayWhichIssuesWaitAndWhy_When_TheReleaseAndThePackAreRead()
    {
        var payments = await RunRdReferenceRunAsync();
        var accounts = await RunRdRunAsync(World.MemberAssistant, Accounts, 1, RunRdSaw.Failed("Accounts T1"));
        await RunRdStartAsync(NoraAssistant, Payments, 2);

        var contents = await ContentsAsync(Release);
        var pack = await PackEntryAs(Nora).PackAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(contents.WaitingCount, Is.EqualTo(3), "waitingCount");
            Assert.That(
                RunRdMarks(contents, Dpt(1), Dpt(2), Dpt(3), Dpt(4), Dpt(5), Dpt(6), Dpt(7), Dpt(8), Dpt(9), Dpt(11)),
                Is.EqualTo(new[]
                {
                    new RunRdMarked(1, RunIssueResult.PASS, CheckedSurface.SCREEN, null, null),
                    new RunRdMarked(1, RunIssueResult.NOT_TESTED, null, null, null),
                    new RunRdMarked(1, RunIssueResult.PASS, CheckedSurface.SCREEN, RunWaitingReason.MUST_TEST_SCREEN, null),
                    new RunRdMarked(1, RunIssueResult.PASS, CheckedSurface.EVIDENCE, null, null),
                    new RunRdMarked(1, RunIssueResult.FAIL, CheckedSurface.SCREEN, RunWaitingReason.FAILED, null),
                    new RunRdMarked(1, RunIssueResult.FAIL, CheckedSurface.SCREEN, RunWaitingReason.FAILED, null),
                    null,
                    new RunRdMarked(1, RunIssueResult.NOT_TESTED, null, null, null),
                    null,
                    null,
                }),
                "the run marked on each row, DPT-1 to DPT-9 and DPT-11");
            Assert.That(Row(contents, Dpt(5)).Run?.RunId, Is.EqualTo(payments), "DPT-5 names the Payments run");
            Assert.That(Row(contents, Dpt(6)).Run?.RunId, Is.EqualTo(accounts), "DPT-6 names the Accounts run");
            Assert.That(RunRdViews.Area(contents, Payments, 1), Is.EqualTo(new RunRdArea(Nora.Id, 1, false)), "Payments part 1");
            Assert.That(RunRdViews.Area(contents, Payments, 2), Is.EqualTo(new RunRdArea(Nora.Id, 1, true)), "Payments part 2, running");
            Assert.That(
                RunRdViews.Area(contents, Accounts, 1), Is.EqualTo(new RunRdArea(World.Member.Id, 1, false)), "Accounts, Milo's");
            Assert.That(RunRdViews.Area(contents, null, 1), Is.EqualTo(new RunRdArea(null, 0, false)), "No area, never run");
            Assert.That(
                pack.Issues.Where(issue => issue.Run?.Waiting is not null).Select(issue => (issue.Key, issue.Run?.Waiting)),
                Is.EquivalentTo(new[]
                {
                    (Dpt(3), (RunWaitingReason?)RunWaitingReason.MUST_TEST_SCREEN),
                    (Dpt(5), (RunWaitingReason?)RunWaitingReason.FAILED),
                }),
                "the pack of Payments part 1 says which wait and why");
        });
    }

    [Test, Category("AC13"), Category("AC14"), Category("TP-064"), Category("TC-RB-049")]
    public async Task Should_EndAWaitOnlyOnAnAnswerOrADecidingRun_When_LaterThingsHappen()
    {
        var (first, keys) = await RunRdNineWaitsAsync();
        await RunRdRecordAsync(keys[0], "PASS", "SCREEN", null);
        await RunRdClearAsync(keys[1]);
        await RunRdRunAsync(
            NoraAssistant,
            Payments,
            1,
            RunRdSaw.Passed("c"),
            RunRdSaw.Failed("d"),
            RunRdSaw.NotRun("e", "no data"),
            RunRdSaw.NotRun("f", "no data"),
            RunRdSaw.NotRun("g", "no data"),
            RunRdSaw.Passed("h"));
        var third = await RunRdStartAsync(NoraAssistant, Payments, 1);
        await RunRdReportAsync(NoraAssistant, third, RunRdSaw.Passed("i"));

        var contents = await ContentsAsync(Release);
        var firstRun = await RunsAs(Nora).GetAsync(Release, first, Cancellation);

        var rows = keys.Select(key => firstRun.Issues.Single(issue => issue.Key == key)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(
                RunRdMarks(contents, [.. keys]),
                Is.EqualTo(new[]
                {
                    new RunRdMarked(1, RunIssueResult.FAIL, CheckedSurface.SCREEN, null, null),
                    new RunRdMarked(1, RunIssueResult.PASS, CheckedSurface.SCREEN, null, null),
                    new RunRdMarked(2, RunIssueResult.PASS, CheckedSurface.SCREEN, null, null),
                    new RunRdMarked(2, RunIssueResult.FAIL, CheckedSurface.SCREEN, RunWaitingReason.FAILED, null),
                    new RunRdMarked(2, RunIssueResult.NOT_TESTED, null, RunWaitingReason.PERSON_VERDICT, null),
                    new RunRdMarked(2, RunIssueResult.NOT_TESTED, null, RunWaitingReason.SCREEN_RETEST, null),
                    new RunRdMarked(2, RunIssueResult.NOT_TESTED, null, RunWaitingReason.EARLIER_FAILURE, 1),
                    new RunRdMarked(2, RunIssueResult.PASS, CheckedSurface.SCREEN, RunWaitingReason.EARLIER_FAILURE, 1),
                    new RunRdMarked(1, RunIssueResult.FAIL, CheckedSurface.SCREEN, RunWaitingReason.FAILED, null),
                }),
                "a to i: answered by a person, by a clear, by a passing run, by a failing run, four left, and one a run has not finished");
            Assert.That(contents.WaitingCount, Is.EqualTo(6), "d to i wait");
            Assert.That(Row(contents, keys[6]).Run?.FailedRun?.RunId, Is.EqualTo(first), "g names the run whose failure still waits");
            Assert.That(
                rows.Select(row => row.Waiting),
                Is.EqualTo(new RunWaitingReason?[]
                {
                    RunWaitingReason.FAILED, RunWaitingReason.PERSON_VERDICT, RunWaitingReason.SCREEN_RETEST,
                    RunWaitingReason.PERSON_VERDICT, RunWaitingReason.PERSON_VERDICT, RunWaitingReason.SCREEN_RETEST,
                    RunWaitingReason.FAILED, RunWaitingReason.FAILED, RunWaitingReason.FAILED,
                }),
                "run 1 keeps why each was held when it finished");
            Assert.That(
                rows.Where((_, index) => index != 7).Select(row => row.Resolved),
                Is.EqualTo(new[] { true, true, true, true, false, false, false, false }),
                "which of run 1's waits are over, h apart");
        });
    }

    [Test, Category("AC15"), Category("TP-065"), Category("TC-RB-050")]
    public async Task Should_MarkTheNewestFinishedRunThatReportedOnTheIssue_When_LaterRunsDoNot()
    {
        await RunRdReferenceRunAsync();
        var second = await RunRdStartAsync(NoraAssistant, Payments, 1);
        await RunRdReportAsync(NoraAssistant, second, RunRdSaw.Passed("T7", "812.50"));
        var whileRunning = await ContentsAsync(Release);
        var third = await RunRdStartAsync(NoraAssistant, Payments, 1);
        var afterAbandoning = await ContentsAsync(Release);
        await RunRdReportAsync(NoraAssistant, third, RunRdSaw.Passed("T1"), RunRdSaw.PassedApi("T2"));
        await RunRdFinishAsync(NoraAssistant, third);

        var finished = await ContentsAsync(Release);

        string[] reported = [Dpt(1), Dpt(3), Dpt(5)];
        var fromRunOne = new[]
        {
            new RunRdMarked(1, RunIssueResult.PASS, CheckedSurface.SCREEN, null, null),
            new RunRdMarked(1, RunIssueResult.PASS, CheckedSurface.SCREEN, RunWaitingReason.MUST_TEST_SCREEN, null),
            new RunRdMarked(1, RunIssueResult.FAIL, CheckedSurface.SCREEN, RunWaitingReason.FAILED, null),
        };
        Assert.Multiple(() =>
        {
            Assert.That(RunRdMarks(whileRunning, reported), Is.EqualTo(fromRunOne), "while run 2 is running");
            Assert.That(RunRdViews.Area(whileRunning, Payments, 1), Is.EqualTo(new RunRdArea(Nora.Id, 2, true)), "run 2 running");
            Assert.That(RunRdMarks(afterAbandoning, reported), Is.EqualTo(fromRunOne), "after run 3 abandoned run 2");
            Assert.That(RunRdViews.Area(afterAbandoning, Payments, 1), Is.EqualTo(new RunRdArea(Nora.Id, 3, true)), "run 3 running");
            Assert.That(
                RunRdMarks(finished, reported),
                Is.EqualTo(new[]
                {
                    new RunRdMarked(3, RunIssueResult.PASS, CheckedSurface.SCREEN, null, null),
                    fromRunOne[1],
                    fromRunOne[2],
                }),
                "run 3 reported on DPT-1 alone");
            Assert.That(RunRdViews.Area(finished, Payments, 1), Is.EqualTo(new RunRdArea(Nora.Id, 3, false)), "nothing running");
        });
    }

    [Test, Category("AC21"), Category("TP-066"), Category("TC-RB-059")]
    public async Task Should_ShowWhatTheRunSawOfTheIssue_When_AFailedVerdictNamesIt()
    {
        var runId = await RunRdReferenceRunAsync();
        await RunRdRecordAsync(Dpt(5), "FAIL", "SCREEN", "amounts lose their decimals", runId);
        await RunRdRecordAsync(Dpt(6), "FAIL", "SCREEN", "the link works twice");

        var csv = await Api.Issues(Nora.Token).GetAsync(Dpt(5), Cancellation);
        var told = (await Api.Issues(NoraAssistant.Token).AgentContextAsync(Dpt(5), Cancellation)).FailedVerdict;
        var password = await Api.Issues(Nora.Token).GetAsync(Dpt(6), Cancellation);
        var toldNothing = (await Api.Issues(NoraAssistant.Token).AgentContextAsync(Dpt(6), Cancellation)).FailedVerdict;
        var history = await VerdictHistoryAsync(Dpt(5));
        var file = (await RunsAs(Nora).GetAsync(Release, runId, Cancellation))
            .Results.Single(result => result.Key == "T7").Attachments.Single().Id;

        var seen = new RunRdEvidence(runId, 1, "T7", "Amount column shows 812.5", file, "csv.png");
        Assert.Multiple(() =>
        {
            Assert.That(RunRdViews.Evidence(csv.Verdicts.Single()), Is.EqualTo(new[] { seen }), "the issue's run evidence");
            Assert.That(
                csv.Verdicts.Single().RunEvidence?.Results.Select(result => result.Key),
                Is.EqualTo(new[] { "T7" }),
                "no other test's result");
            Assert.That(RunRdViews.Evidence(told), Is.EqualTo(new[] { seen }), "the agent context's failed verdict");
            Assert.That(password.Verdicts.Single().RunEvidence, Is.Null, "a verdict that names no run");
            Assert.That(toldNothing?.RunEvidence, Is.Null, "nor in the agent context");
            Assert.That(history.Single().RunEvidence, Is.Null, "the verdict history carries none");
        });
    }
}
