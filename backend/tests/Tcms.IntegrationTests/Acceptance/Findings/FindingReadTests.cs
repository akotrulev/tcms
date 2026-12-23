using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// What the other reads show of a finding, and the prompt that records findings (spec
/// <c>docs/specs/2026-12-20-findings-design.md</c>, "The prompt", <c>## API surface</c> "Changed", AC1, AC3, AC4, AC6, AC7, AC13, AC14,
/// AC16, AC17; scenarios TP-053–061 of <c>docs/test-plans/046-findings.md</c>).
/// </summary>
public sealed class FindingReadTests : ReadFindingTest
{
    private const string TaskTitle = "The refund endpoint answers 500";

    private const string OwnProcedure = "1. Only smoke test.";

    private const string NotIntended = "A zero refund voids the authorisation; that is intended.";

    /// <summary>TD2's <c>W-P</c>: what the report part says whatever the procedure. The wording around them is not specified.</summary>
    private static readonly string[] ReportInstructions = ["seen again", "question", "verify, log, rule or close", "closed"];

    private static readonly string[] RemovedStep = ["Draft bugs"];

    [Test, Category("AC1"), Category("AC4"), Category("TP-053")]
    public async Task Should_ShowEachIssuesFindingsWithATasksUnderItsStory_When_TheReleaseContentsAreRead()
    {
        var run = await ReadStartRunAsync(NoraAssistantRuns);
        var logged = await NoraAssistantFindings.RecordAsync(run.Id, ReadFindingBodies.F1(Shop.Story), Cancellation);
        var closed = await NoraAssistantFindings.RecordAsync(run.Id, ReadFindingBodies.F2(Shop.Story), Cancellation);
        var ofTheTask = await NoraAssistantFindings.RecordAsync(
            run.Id, ReadFindingBodies.F3(Shop.Task).With("title", TaskTitle), Cancellation);
        var bugKey = (await ReadLogAsNewBugAsync(logged)).IssueKey;
        await MemberFindings.CloseAsync(
            closed.Id, ReadFindingBodies.Close("NOT_A_BUG", closed.RowVersion, NotIntended), Cancellation);

        var contents = await ContentsAsync(Release);

        Assert.Multiple(() =>
        {
            Assert.That(
                ReadFindingMarked.Of(Row(contents, Shop.Story).Findings),
                Is.EqualTo(new[]
                {
                    new ReadFindingMarked(
                        logged.Id, Release, 1, ReadFindingBodies.F1Title, FindingKind.BUG, FindingStatus.LOGGED, bugKey),
                    new ReadFindingMarked(
                        closed.Id, Release, 2, ReadFindingBodies.F2Title, FindingKind.QUESTION, FindingStatus.CLOSED, null),
                    new ReadFindingMarked(ofTheTask.Id, Release, 3, TaskTitle, FindingKind.BUG, FindingStatus.OPEN, null),
                }),
                "the story's own and its task's, by number");
            Assert.That(Row(contents, Shop.Bug).Findings, Is.Empty, "nothing was found in the bug");
            Assert.That(Row(contents, Shop.Receipt).Findings, Is.Empty, "nothing was found in the receipt");
        });
    }

    [Test, Category("AC17"), Category("TP-054")]
    public async Task Should_ListTheRunsFindingsAndNoOtherRuns_When_ARunIsRead()
    {
        var first = await ReadStartRunAsync(NoraAssistantRuns);
        var one = await NoraAssistantFindings.RecordAsync(first.Id, ReadFindingBodies.F1(Shop.Story), Cancellation);
        var two = await NoraAssistantFindings.RecordAsync(first.Id, ReadFindingBodies.F3(), Cancellation);
        var second = await ReadStartRunAsync(NoraRuns);
        var three = await NoraFindings.RecordAsync(second.Id, ReadFindingBodies.F2(Shop.Story), Cancellation);

        var firstRead = await MemberRuns.GetAsync(Release, first.Id, Cancellation);
        var secondRead = await MemberRuns.GetAsync(Release, second.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                ReadFindingMarked.Of(firstRead.Findings),
                Is.EqualTo(new[]
                {
                    new ReadFindingMarked(
                        one.Id, Release, 1, ReadFindingBodies.F1Title, FindingKind.BUG, FindingStatus.OPEN, null),
                    new ReadFindingMarked(
                        two.Id, Release, 2, ReadFindingBodies.F3Title, FindingKind.BUG, FindingStatus.OPEN, null),
                }),
                "run 1, one of them found in no issue");
            Assert.That(
                ReadFindingMarked.Of(secondRead.Findings),
                Is.EqualTo(new[]
                {
                    new ReadFindingMarked(
                        three.Id, Release, 3, ReadFindingBodies.F2Title, FindingKind.QUESTION, FindingStatus.OPEN, null),
                }),
                "run 2");
        });
    }

    [Test, Category("AC6"), Category("TP-055")]
    public async Task Should_LinkBothIssuesPages_When_AFindingIsLoggedAsANewBug()
    {
        var run = await ReadStartRunAsync(NoraAssistantRuns);
        var one = await NoraAssistantFindings.RecordAsync(run.Id, ReadFindingBodies.F1(Shop.Story), Cancellation);
        var two = await NoraAssistantFindings.RecordAsync(run.Id, ReadFindingBodies.F2(Shop.Story), Cancellation);
        var bugKey = (await ReadLogAsNewBugAsync(one)).IssueKey;
        await ReadMakeOlderAsync(one);

        var bug = await ReadIssueAsync(bugKey);
        var story = await ReadIssueAsync(Shop.Story);

        Assert.Multiple(() =>
        {
            Assert.That(bug.LoggedFrom.Select(finding => finding.Id), Is.EqualTo(new[] { one.Id }), "the bug's loggedFrom");
            Assert.That(
                bug.LoggedFrom.Select(finding =>
                    (finding.Number, finding.FoundInKey, finding.StackName, finding.Version, finding.Status, finding.IssueKey)),
                Is.EqualTo(new[] { (1, (string?)Shop.Story, "Backend", "2.4.0", FindingStatus.LOGGED, bugKey) }),
                "found by testing: the finding, its release and where it was found");
            Assert.That(bug.Findings, Is.Empty, "nothing was found in the new bug");
            Assert.That(
                story.Findings.Select(finding => finding.Id),
                Is.EqualTo(new[] { two.Id, one.Id }),
                "the findings found in the story, logged or not, newest first");
            Assert.That(
                story.Findings.Where(finding => finding.Id == one.Id).Select(finding => finding.IssueKey),
                Is.EqualTo(new[] { bugKey }),
                "the story's page names the bug");
            Assert.That(story.LoggedFrom, Is.Empty, "no finding was logged to the story");
        });
    }

    [Test, Category("AC6"), Category("AC7"), Category("TP-056")]
    public async Task Should_NameTheFindingOnlyOnTheVerdictItMade_When_VerdictsAreRead()
    {
        var four = (await ReadRecordFourAsync()).Four;
        await MemberFindings.LogAsync(four.Id, ReadFindingBodies.StillFails(four.RowVersion), Cancellation);
        await MemberVerdicts.RecordAsync(Release, Shop.Receipt, VerdictBodies.Failed("No receipt is sent."), Cancellation);

        var madeHistory = await VerdictHistoryAsync(Shop.Bug);
        var madeIssue = await ReadIssueAsync(Shop.Bug);
        var plainHistory = await VerdictHistoryAsync(Shop.Receipt);
        var plainIssue = await ReadIssueAsync(Shop.Receipt);
        var contents = await ContentsAsync(Release);

        var made = (Id: (Guid?)four.Id, Number: (int?)4);
        var none = (Id: (Guid?)null, Number: (int?)null);
        Assert.Multiple(() =>
        {
            Assert.That(
                madeHistory.Select(verdict => (Id: verdict.FindingId, Number: verdict.FindingNumber)),
                Is.EqualTo(new[] { made }),
                "the history");
            Assert.That(
                madeIssue.Verdicts.Select(verdict => (Id: verdict.FindingId, Number: verdict.FindingNumber)),
                Is.EqualTo(new[] { made }),
                "on the issue");
            Assert.That(
                (Id: Row(contents, Shop.Bug).Verdict?.FindingId, Number: Row(contents, Shop.Bug).Verdict?.FindingNumber),
                Is.EqualTo(made),
                "the release row's summary");
            Assert.That(
                plainHistory.Select(verdict => (Id: verdict.FindingId, Number: verdict.FindingNumber)),
                Is.EqualTo(new[] { none }),
                "a verdict with no finding, in the history");
            Assert.That(
                plainIssue.Verdicts.Select(verdict => (Id: verdict.FindingId, Number: verdict.FindingNumber)),
                Is.EqualTo(new[] { none }),
                "and on the issue");
        });
    }

    [Test, Category("AC13"), Category("TP-057")]
    public async Task Should_CountOnlyOpenFindingsAndStillClose_When_SomeAreLeftOpen()
    {
        var findings = await ReadRecordFourAsync();
        await ReadLogAsNewBugAsync(findings.One);
        await MemberFindings.CloseAsync(
            findings.Three.Id,
            ReadFindingBodies.Close("CANNOT_REPRODUCE", findings.Three.RowVersion, "The footer reads 2026."),
            Cancellation);

        var before = await ContentsAsync(Release);
        var notPassed = before.Issues.Where(issue => issue.TestState != IssueTestState.PASSED).Select(issue => issue.Key);
        await RunStartCloseAsync(notPassed.ToArray());
        var after = await ContentsAsync(Release);

        Assert.Multiple(() =>
        {
            Assert.That(before.OpenFindingCount, Is.EqualTo(2), "the question and F4; not the logged one, not the closed one");
            Assert.That(after.Status, Is.EqualTo(ReleaseStatus.CLOSED), "open findings never stop a close");
            Assert.That(after.OpenFindingCount, Is.EqualTo(2), "they stay to be verified");
        });
    }

    [Test, Category("AC14"), Category("TP-058")]
    public async Task Should_HaveTheAssistantRecordFindingsAndNeverDecide_When_TheStackUsesTheDefaultProcedure()
    {
        var prompt = await ReadPromptAsync();

        var report = RunRdPrompt.Under(prompt, "## Report");
        Assert.Multiple(() =>
        {
            Assert.That(PackPromptText.Missing(report, ReportInstructions), Is.Empty, $"the report part\n{prompt}");
            Assert.That(PackPromptText.Found(prompt, RemovedStep), Is.Empty, $"the step is gone\n{prompt}");
            Assert.That(
                PackPromptText.Flat(prompt),
                Does.Match(PackPromptText.InOrder(PackPromptLiterals.DefaultProcedure.Take(8))),
                "the eight other steps of the default procedure stay");
        });
    }

    [Test, Category("AC14"), Category("TP-059")]
    public async Task Should_KeepTheReportInstructions_When_TheStackHasItsOwnProcedure()
    {
        await Api.Stacks(World.Manager.Token).UpdateAsync(
            Backend.Stack, PackPromptBodies.Procedure("Backend", OwnProcedure), HttpStatusCode.OK, Cancellation);

        var prompt = await ReadPromptAsync();

        var report = RunRdPrompt.Under(prompt, "## Report");
        Assert.Multiple(() =>
        {
            Assert.That(PackPromptText.Missing(prompt, [OwnProcedure]), Is.Empty, $"the stack's procedure\n{prompt}");
            Assert.That(
                PackPromptText.Found(prompt, PackPromptLiterals.DefaultProcedure), Is.Empty, $"instead of the default\n{prompt}");
            Assert.That(PackPromptText.Missing(report, ReportInstructions), Is.Empty, $"the report part\n{prompt}");
            Assert.That(PackPromptText.Found(prompt, RemovedStep), Is.Empty, $"no bug drafting\n{prompt}");
        });
    }

    [Test, Category("AC16"), Category("TP-060")]
    public async Task Should_GiveTheFindingWithItsReportAndFiles_When_TheFailedVerdictCameFromOne()
    {
        var run = await ReadStartRunAsync(NoraAssistantRuns);
        var shot = await ReadDraftAsync(NoraAssistant, "split-total.png", "total 45.00 on screen");
        var finding = await NoraAssistantFindings.RecordAsync(
            run.Id,
            ReadFindingBodies.F4(Shop.Bug).Without("noFileReason").With("draftIds", new[] { shot }),
            Cancellation);
        await MemberFindings.LogAsync(finding.Id, ReadFindingBodies.StillFails(finding.RowVersion), Cancellation);
        await MemberVerdicts.RecordAsync(Release, Shop.Receipt, VerdictBodies.Failed("No receipt is sent."), Cancellation);
        var developer = Api.Issues(World.MemberAssistant.Token);

        var fromFinding = (await developer.AgentContextAsync(Shop.Bug, Cancellation)).FailedVerdict;
        var plain = (await developer.AgentContextAsync(Shop.Receipt, Cancellation)).FailedVerdict;

        var given = fromFinding?.Finding;
        Assert.That(given, Is.Not.Null, "the failed verdict's finding");
        var developerFindings = ReadFindingsAs(World.MemberAssistant);
        var file = await developerFindings.FileRawAsync(finding.Id, shot, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That((given!.Id, given.Number), Is.EqualTo((finding.Id, 1)));
            Assert.That(given.Title, Is.EqualTo(ReadFindingBodies.F4Title));
            Assert.That(given.Steps, Is.EqualTo(ReadFindingBodies.F4Steps));
            Assert.That(given.Expected, Is.EqualTo(ReadFindingBodies.F4Expected));
            Assert.That(given.Actual, Is.EqualTo(ReadFindingBodies.F4Actual));
            Assert.That(
                given.Attachments.Select(attachment => (attachment.Id, attachment.Filename)),
                Is.EqualTo(new[] { (shot, "split-total.png") }));
            Assert.That(
                given.Attachments.Select(attachment => attachment.Url),
                Has.All.EndsWith(developerFindings.FilePath(finding.Id, shot)));
            Assert.That(file.StatusCode, Is.EqualTo(HttpStatusCode.OK), file.Content);
            Assert.That(file.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("total 45.00 on screen")), "the file is read");
            Assert.That(plain, Is.Not.Null, "the other issue failed too");
            Assert.That(plain?.Finding, Is.Null, "a verdict that no finding made carries none");
        });
    }

    [Test, Category("AC3"), Category("TP-061")]
    public async Task Should_RefuseToRemoveARunFile_When_ALoggedFindingCitesItsResult()
    {
        var citedWhileOpen = await RunStartRunbookTestAsync(
            "Refund above the limit",
            RunFinBodies.RunbookTest("Refund above the limit", [RunFinBodies.CarryIssue(Shop.Story)]));
        var citedWhenLogged = await RunStartRunbookTestAsync(
            "Refund a late payment",
            RunFinBodies.RunbookTest("Refund a late payment", [RunFinBodies.CarryIssue(Shop.Story)]));
        var run = await ReadStartRunAsync(NoraAssistantRuns);
        var openShot = await ReadDraftAsync(NoraAssistant, "refund-total.png", "refund total 512.00 on screen");
        var loggedShot = await ReadDraftAsync(NoraAssistant, "late-refund.png", "late refund accepted");
        await NoraAssistantRuns.ResultAsync(
            Release,
            run.Id,
            citedWhileOpen.Id,
            RunStartBodies.Failed(ReadFindingBodies.Observed).With("draftIds", new[] { openShot }),
            Cancellation);
        await NoraAssistantRuns.ResultAsync(
            Release,
            run.Id,
            citedWhenLogged.Id,
            RunStartBodies.Failed("The late refund is sent.").With("draftIds", new[] { loggedShot }),
            Cancellation);
        var open = await NoraAssistantFindings.RecordAsync(
            run.Id, ReadFindingBodies.F1Citing(Shop.Story, citedWhileOpen.Id), Cancellation);
        var toLog = await NoraAssistantFindings.RecordAsync(
            run.Id,
            ReadFindingBodies.F1Citing(Shop.Story, citedWhenLogged.Id).With("title", "A late refund is not refused"),
            Cancellation);
        var bugKey = (await ReadLogAsNewBugAsync(toLog)).IssueKey;

        var ofTheOpen = await ManagerRuns.RemoveFileRawAsync(Release, run.Id, openShot, Cancellation);
        var ofTheLogged = await ManagerRuns.RemoveFileRawAsync(Release, run.Id, loggedShot, Cancellation);

        var stillOpen = await NoraFindings.GetAsync(open.Id, Cancellation);
        var bug = await ReadIssueAsync(bugKey);
        var results = (await NoraRuns.GetAsync(Release, run.Id, Cancellation)).Results;
        Assert.That(ofTheOpen.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), $"cited by an open finding only: {ofTheOpen.Content}");
        AssertProblem(ofTheLogged, HttpStatusCode.UnprocessableEntity, "finding-logged");
        Assert.Multiple(() =>
        {
            Assert.That(stillOpen.Attachments, Is.Empty, "the open finding lost the removed file");
            Assert.That(bug.Attachments.Select(file => file.Id), Is.EqualTo(new[] { loggedShot }), "the bug still has its evidence");
            Assert.That(
                results.SelectMany(result => result.Attachments).Select(file => file.Id),
                Is.EqualTo(new[] { loggedShot }),
                "the run keeps the refused file");
        });
    }
}
