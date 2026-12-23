using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// The linked cases of a release issue (spec <c>docs/specs/2026-12-20-test-cases-by-area-design.md</c>, AC8–AC10, AC13, AC14 and AC17;
/// cases <c>docs/test-cases/047-test-cases-by-area.md</c>, worked examples W-3 to W-6).
/// </summary>
public sealed class ReleaseCaseTests : ReleaseCaseTest
{
    [Test, Category("AC8"), Category("TP-024")]
    public async Task Should_CountCasesResultsAndWaitingItemsPerIssue_When_AStoryAlsoCountsItsTasksCases()
    {
        var tc1 = await ReleaseCaseCreateAsync("Refund a card payment in full");
        var tc2 = await ReleaseCaseCreateAsync("Partial refund leaves the remainder captured");
        var tc3 = await ReleaseCaseCreateAsync("Refund above 500.00 EUR needs a second approver");
        var tc4 = await ReleaseCaseCreateAsync("Refund receipt is emailed");
        var tc5 = await ReleaseCaseCreateAsync("Export payments as CSV");
        var tc7 = await ReleaseCaseCreateAsync("Reset a password by email");
        var tc8 = await ReleaseCaseCreateAsync("Sign-in locks after 5 attempts");
        var story = await ReleaseCaseStoryAsync("Refund a card payment");
        var firstTask = await ReleaseCaseSubTaskAsync(story, "Refund API");
        var secondTask = await ReleaseCaseSubTaskAsync(story, "Refund screen");
        var task = await VerdictDoneAsync("Staff refund list", Payments);
        await ReleaseCaseLinkAsync(task, tc1, tc2, tc3, tc4, tc5);
        await ReleaseCaseLinkAsync(story, tc1);
        await ReleaseCaseLinkAsync(firstTask, tc1, tc2);
        await ReleaseCaseLinkAsync(secondTask, tc4);
        await CutAsync(Release);
        var suggested = await CasesAs(World.MemberAssistant).SuggestAsync(
            task, [(tc7.Key, "Checks Reset a password by email"), (tc8.Key, "Checks Sign-in locks after 5 attempts")], Cancellation);
        var proposal = await Api.AiProposals(World.MemberAssistant.Token).FileRawAsync(
            World.Project,
            new CaseBody()
                .With("testCase", new CaseBody().With("title", "Staff see refunds older than 90 days"))
                .With("issueKey", task)
                .With("reason", "No case covers it.")
                .ToJson(),
            null,
            Cancellation);
        var run = await ReleaseCaseBackendRunAsync("Regression", tc1, tc2, tc3, tc4, tc5);
        await ReleaseCaseRecordAsync(run, tc1, "PASSED");
        await ReleaseCaseRecordAsync(run, tc2, "FAILED");
        await ReleaseCaseRecordAsync(run, tc3, "BLOCKED");
        await ReleaseCaseRecordAsync(run, tc5, "PASSED");
        await ReleaseCaseExecutedAsync(run, tc5, task, -1);
        Assert.Multiple(() =>
        {
            Assert.That(suggested.Items.Select(item => item.Added), Is.EqualTo(new[] { true, true }), "two suggestions wait");
            Assert.That(proposal.StatusCode, Is.EqualTo(HttpStatusCode.Created), proposal.Content);
        });

        var contents = await ContentsAsync(Release);
        var storyCases = await MemberCases.CasesAsync(Release, story, Cancellation);

        var counts = Row(contents, task).Cases;
        var storyCounts = Row(contents, story).Cases;
        Assert.Multiple(() =>
        {
            Assert.That(counts.Linked, Is.EqualTo(5), "linked");
            Assert.That(counts.Passed, Is.EqualTo(1), "passed");
            Assert.That(counts.Failed, Is.EqualTo(1), "failed");
            Assert.That(counts.BlockedOrSkipped, Is.EqualTo(1), "blockedOrSkipped");
            Assert.That(counts.NotRun, Is.EqualTo(1), "notRun");
            Assert.That(counts.Stale, Is.EqualTo(1), "stale");
            Assert.That(counts.ToReview, Is.EqualTo(3), "two suggestions and one proposal wait");
            Assert.That(counts.CaseIds, Is.EquivalentTo(new[] { tc1.Id, tc2.Id, tc3.Id, tc4.Id, tc5.Id }));
            Assert.That(storyCounts.Linked, Is.EqualTo(3), "story linked: TC-1 counts once");
            Assert.That(storyCounts.Passed, Is.EqualTo(1), "story passed");
            Assert.That(storyCounts.Failed, Is.EqualTo(1), "story failed");
            Assert.That(storyCounts.BlockedOrSkipped, Is.Zero, "story blockedOrSkipped");
            Assert.That(storyCounts.NotRun, Is.EqualTo(1), "story notRun");
            Assert.That(storyCounts.Stale, Is.Zero, "story stale");
            Assert.That(storyCounts.CaseIds, Is.EquivalentTo(new[] { tc1.Id, tc2.Id, tc4.Id }));
            Assert.That(storyCases.Cases.Select(item => item.CaseKey), Is.EqualTo(new[] { tc1.Key, tc2.Key, tc4.Key }));
            Assert.That(storyCases.SuggestedResult, Is.EqualTo(ReleaseIssueCasesSuggestedResult.FAIL));
        });
    }

    [Test, Category("AC9"), Category("TP-025")]
    public async Task Should_ShowEachCasesResultAndNotCountOneFromBeforeTheLastDone_When_AClearedFailureCutsNothingOff()
    {
        var notRun = await ReleaseCaseCreateAsync("Refund a card payment in full");
        var stale = await ReleaseCaseCreateAsync("Partial refund leaves the remainder captured");
        var passed = await ReleaseCaseCreateAsync("Refund above 500.00 EUR needs a second approver");
        var failed = await ReleaseCaseCreateAsync("Refund receipt is emailed");
        var blocked = await ReleaseCaseCreateAsync("Export payments as CSV");
        var skipped = await ReleaseCaseCreateAsync("Reset a password by email");
        var first = await ReleaseCaseCreateAsync("Staff list refunds");
        var second = await ReleaseCaseCreateAsync("Staff filter refunds");
        var export = await VerdictDoneAsync("Export refunds", Payments);
        var cleared = await VerdictDoneAsync("Staff refund list", Payments);
        await ReleaseCaseLinkAsync(export, notRun, stale, passed, failed, blocked, skipped);
        await ReleaseCaseLinkAsync(cleared, first, second);
        await CutAsync(Release);
        var run = await ReleaseCaseBackendRunAsync("Regression", notRun, stale, passed, failed, blocked, skipped);
        await ReleaseCaseRecordAsync(run, stale, "FAILED");
        await ReleaseCaseRecordAsync(run, passed, "PASSED");
        await ReleaseCaseRecordAsync(run, failed, "FAILED");
        await ReleaseCaseRecordAsync(run, blocked, "BLOCKED");
        await ReleaseCaseRecordAsync(run, skipped, "SKIPPED");
        await ReleaseCaseExecutedAsync(run, stale, export, -1);
        await ReleaseCaseExecutedAsync(run, passed, export, 0);
        await ReleaseCaseExecutedAsync(run, failed, export, 1);
        await ReleaseCaseExecutedAsync(run, blocked, export, 1);
        await ReleaseCaseExecutedAsync(run, skipped, export, 1);
        var doneAt = await ReleaseCaseDoneAtAsync(export);

        var read = await MemberCases.CasesAsync(Release, export, Cancellation);
        var counts = (await VerdictRowAsync(export)).Cases;

        var clearedRun = await ReleaseCaseBackendRunAsync("Staff", first, second);
        await ReleaseCaseRecordAsync(clearedRun, first, "PASSED");
        await ReleaseCaseRecordAsync(clearedRun, second, "PASSED");
        await ReleaseCaseLetTimePassAsync();
        var failure = await MemberVerdicts.RecordAsync(Release, cleared, VerdictBodies.Failed("typo"), Cancellation);
        var statusAfterFail = await VerdictStatusAsync(cleared);
        await ReleaseCaseLetTimePassAsync();
        await MemberVerdicts.ClearAsync(Release, cleared, failure.Verdict?.Id, Cancellation);
        var statusAfterClear = await VerdictStatusAsync(cleared);
        var doneAgainAt = await ReleaseCaseDoneAtAsync(cleared);
        var afterClear = await MemberCases.CasesAsync(Release, cleared, Cancellation);
        var countsAfterClear = (await VerdictRowAsync(cleared)).Cases;

        Guid?[] runIds = [null, run.Id, run.Id, run.Id, run.Id, run.Id];
        string?[] runKeys = [null, run.Key, run.Key, run.Key, run.Key, run.Key];
        Guid?[] testers = [null, World.Member.Id, World.Member.Id, World.Member.Id, World.Member.Id, World.Member.Id];
        DateTimeOffset?[] times =
            [null, doneAt.AddSeconds(-1), doneAt, doneAt.AddSeconds(1), doneAt.AddSeconds(1), doneAt.AddSeconds(1)];
        StatusKind?[] kinds = [null, StatusKind.FAILED, StatusKind.PASSED, StatusKind.FAILED, StatusKind.BLOCKED, StatusKind.SKIPPED];
        Assert.Multiple(() =>
        {
            Assert.That(
                read.Cases.Select(item => item.CaseKey),
                Is.EqualTo(new[] { notRun.Key, stale.Key, passed.Key, failed.Key, blocked.Key, skipped.Key }));
            Assert.That(
                read.Cases.Select(item => item.Outcome),
                Is.EqualTo(new[]
                {
                    ReleaseCaseOutcome.NOT_RUN, ReleaseCaseOutcome.STALE, ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.FAILED,
                    ReleaseCaseOutcome.BLOCKED_OR_SKIPPED, ReleaseCaseOutcome.BLOCKED_OR_SKIPPED,
                }));
            Assert.That(read.Cases.Select(item => item.StatusKind), Is.EqualTo(kinds));
            Assert.That(read.Cases.Select(item => item.RunId), Is.EqualTo(runIds));
            Assert.That(read.Cases.Select(item => item.RunKey), Is.EqualTo(runKeys));
            Assert.That(read.Cases.Select(item => item.ExecutedBy?.Id), Is.EqualTo(testers));
            Assert.That(read.Cases.Select(item => item.ExecutedAt), Is.EqualTo(times));
            Assert.That(counts.Linked, Is.EqualTo(6), "linked");
            Assert.That(counts.Passed, Is.EqualTo(1), "passed");
            Assert.That(counts.Failed, Is.EqualTo(1), "the stale failure is not counted as failed");
            Assert.That(counts.BlockedOrSkipped, Is.EqualTo(2), "blockedOrSkipped");
            Assert.That(counts.NotRun, Is.EqualTo(1), "notRun");
            Assert.That(counts.Stale, Is.EqualTo(1), "stale");
            Assert.That(statusAfterFail, Is.EqualTo("Working"), "the failure moved the issue out of Done");
            Assert.That(statusAfterClear, Is.EqualTo("Done"), "the clear moved it back");
            Assert.That(
                afterClear.Cases.Select(item => item.ExecutedAt),
                Is.All.LessThan(doneAgainAt),
                "both results are older than the done time the clear gave the issue");
            Assert.That(
                afterClear.Cases.Select(item => item.Outcome),
                Is.EqualTo(new[] { ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.PASSED }),
                "a cleared failure cuts no result off");
            Assert.That(afterClear.SuggestedResult, Is.EqualTo(ReleaseIssueCasesSuggestedResult.PASS));
            Assert.That(countsAfterClear.Passed, Is.EqualTo(2), "passed after the clear");
            Assert.That(countsAfterClear.Stale, Is.Zero, "stale after the clear");
        });
    }

    [Test, Category("AC9"), Category("TP-026")]
    public async Task Should_CountOnlyTheReleasesVersionAndStack_When_ResultsComeFromOtherRunsAndFromCi()
    {
        const string automationKey = "com.acme.RefundTest#refundsInFull";
        var exact = await ReleaseCaseCreateAsync("Refund a card payment in full");
        var otherCasing = await ReleaseCaseCreateAsync("Partial refund leaves the remainder captured");
        var otherStack = await ReleaseCaseCreateAsync("Refund above 500.00 EUR needs a second approver");
        var otherVersion = await ReleaseCaseCreateAsync("Refund receipt is emailed");
        var noStack = await ReleaseCaseCreateAsync("Export payments as CSV");
        var noVersion = await ReleaseCaseCreateAsync("Reset a password by email");
        var newerElsewhere = await ReleaseCaseCreateAsync("Sign-in locks after 5 attempts");
        var fromCi = await ReleaseCaseCreateAsync("Refund the whole captured amount", automationKey);
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var key = await VerdictDoneAsync("Staff refund list", Payments);
        await ReleaseCaseLinkAsync(key, exact, otherCasing, otherStack, otherVersion, noStack, noVersion, newerElsewhere, fromCi);
        var web = await FileAsync("Task", "Web: refund button", Payments);
        await InAsync(web, frontend);
        await CutAsync(Release);
        var unreleased = await ReleaseCaseUnreleasedAsync("Nightly cleanup");

        var exactRun = await ReleaseCaseRunAsync("Exact", "2.4.0", "Backend", exact);
        var casingRun = await ReleaseCaseRunAsync("Casing", "2.4.0", "BACKEND", otherCasing);
        var stackRun = await ReleaseCaseRunAsync("Other stack", "2.4.0", "Frontend", otherStack);
        var versionRun = await ReleaseCaseRunAsync("Other version", "2.3.0", "Backend", otherVersion);
        var noStackRun = await ReleaseCaseRunAsync("No stack", "2.4.0", null, noStack);
        var noVersionRun = await ReleaseCaseRunAsync("No version", null, null, noVersion);
        var backendRun = await ReleaseCaseRunAsync("Backend", "2.4.0", "Backend", newerElsewhere);
        var frontendRun = await ReleaseCaseRunAsync("Frontend", "2.4.0", "Frontend", newerElsewhere);
        await ReleaseCaseRecordAsync(exactRun, exact, "PASSED");
        await ReleaseCaseRecordAsync(casingRun, otherCasing, "PASSED");
        await ReleaseCaseRecordAsync(stackRun, otherStack, "PASSED");
        await ReleaseCaseRecordAsync(versionRun, otherVersion, "PASSED");
        await ReleaseCaseRecordAsync(noStackRun, noStack, "PASSED");
        await ReleaseCaseRecordAsync(noVersionRun, noVersion, "PASSED");
        await ReleaseCaseRecordAsync(backendRun, newerElsewhere, "PASSED");
        await ReleaseCaseRecordAsync(frontendRun, newerElsewhere, "FAILED");
        await ReleaseCaseExecutedAsync(backendRun, newerElsewhere, key, 1);
        await ReleaseCaseExecutedAsync(frontendRun, newerElsewhere, key, 2);
        var report = JUnitReportBuilder.Report(JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull", "Amount differs"));
        var posted = await Api.Ingestions(World.Ci.Token).IngestAsync(
            World.Project,
            IngestionBodies.Junit(report).With("releaseVersion", "2.4.0").With("releaseStack", "Backend"),
            Ids.NewId().ToString("N"),
            HttpStatusCode.Created,
            Cancellation);

        var oneStack = await MemberCases.CasesAsync(Release, key, Cancellation);
        await Api.Releases(World.Member.Token).UpdateAsync(frontend.Release, new CaseBody().With("version", "2.4.0"), Cancellation);
        var twoStacks = await MemberCases.CasesAsync(Release, key, Cancellation);
        var openRelease = await MemberCases.CasesRawAsync(frontend.Release, web, Cancellation);
        var notInRelease = await MemberCases.CasesRawAsync(Release, unreleased, Cancellation);

        string?[] runKeys =
            [exactRun.Key, casingRun.Key, null, null, noStackRun.Key, null, backendRun.Key, posted.RunKey];
        Assert.Multiple(() =>
        {
            Assert.That(posted.MatchedCount, Is.EqualTo(1), "CI matched the case");
            Assert.That(
                oneStack.Cases.Select(item => item.Outcome),
                Is.EqualTo(new[]
                {
                    ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.NOT_RUN, ReleaseCaseOutcome.NOT_RUN,
                    ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.NOT_RUN, ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.FAILED,
                }),
                "while only Backend has 2.4.0");
            Assert.That(oneStack.Cases.Select(item => item.RunKey), Is.EqualTo(runKeys));
            Assert.That(
                twoStacks.Cases.Select(item => item.Outcome),
                Is.EqualTo(new[]
                {
                    ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.NOT_RUN, ReleaseCaseOutcome.NOT_RUN,
                    ReleaseCaseOutcome.NOT_RUN, ReleaseCaseOutcome.NOT_RUN, ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.FAILED,
                }),
                "once Frontend has 2.4.0 too, a result naming no stack counts no more");
            AssertProblem(openRelease, HttpStatusCode.UnprocessableEntity, "release-not-cut");
            AssertProblem(notInRelease, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
        });
    }

    [Test, Category("AC10"), Category("TP-027")]
    public async Task Should_SuggestFailOrPassOnlyForADoneIssueAndRecordNothing_When_ItsResultsAreRead()
    {
        var pass = await ReleaseCaseCreateAsync("Refund a card payment in full");
        var secondPass = await ReleaseCaseCreateAsync("Partial refund leaves the remainder captured");
        var fail = await ReleaseCaseCreateAsync("Refund above 500.00 EUR needs a second approver");
        var blocked = await ReleaseCaseCreateAsync("Refund receipt is emailed");
        var notRun = await ReleaseCaseCreateAsync("Export payments as CSV");
        var stalePass = await ReleaseCaseCreateAsync("Reset a password by email");
        var staleFail = await ReleaseCaseCreateAsync("Sign-in locks after 5 attempts");
        var keys = await ReleaseCaseDoneIssuesAsync(12);
        await ReleaseCaseLinkAsync(keys[0], fail, pass);
        await ReleaseCaseLinkAsync(keys[1], fail, notRun);
        await ReleaseCaseLinkAsync(keys[2], fail, stalePass);
        await ReleaseCaseLinkAsync(keys[3], pass);
        await ReleaseCaseLinkAsync(keys[4], pass, secondPass);
        await ReleaseCaseLinkAsync(keys[6], pass, notRun);
        await ReleaseCaseLinkAsync(keys[7], pass, stalePass);
        await ReleaseCaseLinkAsync(keys[8], pass, staleFail);
        await ReleaseCaseLinkAsync(keys[9], pass, blocked);
        await ReleaseCaseLinkAsync(keys[10], fail);
        await ReleaseCaseLinkAsync(keys[11], pass);
        await CutAsync(Release);
        var run = await ReleaseCaseBackendRunAsync("Regression", pass, secondPass, fail, blocked, notRun, stalePass, staleFail);
        await ReleaseCaseRecordAsync(run, pass, "PASSED");
        await ReleaseCaseRecordAsync(run, secondPass, "PASSED");
        await ReleaseCaseRecordAsync(run, fail, "FAILED");
        await ReleaseCaseRecordAsync(run, blocked, "BLOCKED");
        await ReleaseCaseRecordAsync(run, stalePass, "PASSED");
        await ReleaseCaseRecordAsync(run, staleFail, "FAILED");
        await ReleaseCaseExecutedAsync(run, stalePass, keys[0], -1);
        await ReleaseCaseExecutedAsync(run, staleFail, keys[0], -1);
        await VerdictMoveAsync(keys[10], IssueStatusRole.WORKING);
        await VerdictMoveAsync(keys[11], IssueStatusRole.WORKING);

        var reads = await ReleaseCaseReadsAsync(Release, [.. keys]);
        var history = await VerdictHistoryAsync(keys[0]);
        var row = await VerdictRowAsync(keys[3]);
        var status = await VerdictStatusAsync(keys[0]);

        ReleaseIssueCasesSuggestedResult?[] suggested =
        [
            ReleaseIssueCasesSuggestedResult.FAIL, ReleaseIssueCasesSuggestedResult.FAIL, ReleaseIssueCasesSuggestedResult.FAIL,
            ReleaseIssueCasesSuggestedResult.PASS, ReleaseIssueCasesSuggestedResult.PASS,
            null, null, null, null, null, null, null,
        ];
        Assert.Multiple(() =>
        {
            Assert.That(reads.Select(read => read.Cases.Count), Is.EqualTo(new[] { 2, 2, 2, 1, 2, 0, 2, 2, 2, 2, 1, 1 }));
            Assert.That(reads.Select(read => read.SuggestedResult), Is.EqualTo(suggested));
            Assert.That(history, Is.Empty, "reading records no verdict");
            Assert.That(row.TestState, Is.EqualTo(IssueTestState.TO_TEST));
            Assert.That(row.Verdict, Is.Null);
            Assert.That(status, Is.EqualTo("Done"), "reading moves nothing");
        });
    }

    [Test, Category("AC13"), Category("TP-030")]
    public async Task Should_CountNothingAndTestAndCloseAsBefore_When_NoCaseIsLinked()
    {
        var keys = await VerdictCutAsync(2);
        var steps = new StepClient(Api, World.Member.Token);

        var contents = await ContentsAsync(Release);
        var read = await MemberCases.CasesAsync(Release, keys[0], Cancellation);
        var first = await MemberVerdicts.RecordAsync(Release, keys[0], VerdictBodies.Passed(), Cancellation);
        var second = await MemberVerdicts.RecordAsync(Release, keys[1], VerdictBodies.Passed(), Cancellation);
        await steps.MarkAsync(Release, StepBodies.Step([]), Cancellation);
        await steps.SmokeAsync(Release, StepBodies.Smoke("PASS"), Cancellation);
        var closed = (await steps.CloseAsync(Release, StepBodies.Step([]), Cancellation)).Releases[0];

        var counts = contents.Issues.Select(issue => issue.Cases).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(counts.Select(count => count.Linked), Is.EqualTo(new[] { 0, 0 }), "linked");
            Assert.That(counts.Select(count => count.Passed), Is.EqualTo(new[] { 0, 0 }), "passed");
            Assert.That(counts.Select(count => count.Failed), Is.EqualTo(new[] { 0, 0 }), "failed");
            Assert.That(counts.Select(count => count.BlockedOrSkipped), Is.EqualTo(new[] { 0, 0 }), "blockedOrSkipped");
            Assert.That(counts.Select(count => count.NotRun), Is.EqualTo(new[] { 0, 0 }), "notRun");
            Assert.That(counts.Select(count => count.Stale), Is.EqualTo(new[] { 0, 0 }), "stale");
            Assert.That(counts.Select(count => count.ToReview), Is.EqualTo(new[] { 0, 0 }), "toReview");
            Assert.That(counts.SelectMany(count => count.CaseIds), Is.Empty);
            Assert.That(read.Cases, Is.Empty);
            Assert.That(read.SuggestedResult, Is.Null);
            Assert.That(read.OpenRun, Is.Null);
            Assert.That(first.TestState, Is.EqualTo(IssueTestState.PASSED));
            Assert.That(second.TestState, Is.EqualTo(IssueTestState.PASSED));
            Assert.That(closed.Status, Is.EqualTo(ReleaseStatus.CLOSED));
        });
    }

    [Test, Category("AC14"), Category("TP-031")]
    public async Task Should_StillAnswerTheCasesResultsAndCounts_When_TheReleaseIsClosed()
    {
        var testCase = await ReleaseCaseCreateAsync("Refund a card payment in full");
        var key = await VerdictDoneAsync("Staff refund list", Payments);
        await ReleaseCaseLinkAsync(key, testCase);
        await CutAsync(Release);
        var run = await ReleaseCaseBackendRunAsync("Regression", testCase);
        await ReleaseCaseRecordAsync(run, testCase, "PASSED");
        await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Passed(), Cancellation);
        var steps = new StepClient(Api, World.Member.Token);
        await steps.MarkAsync(Release, StepBodies.Step([]), Cancellation);
        await steps.SmokeAsync(Release, StepBodies.Smoke("PASS"), Cancellation);
        var closed = (await steps.CloseAsync(Release, StepBodies.Step([]), Cancellation)).Releases[0];
        var doneAt = await ReleaseCaseDoneAtAsync(key);

        var read = await MemberCases.CasesAsync(Release, key, Cancellation);
        var counts = (await VerdictRowAsync(key)).Cases;

        Assert.Multiple(() =>
        {
            Assert.That(closed.Status, Is.EqualTo(ReleaseStatus.CLOSED));
            Assert.That(read.Cases.Select(item => item.CaseKey), Is.EqualTo(new[] { testCase.Key }));
            Assert.That(read.Cases.Select(item => item.CaseId), Is.EqualTo(new[] { testCase.Id }));
            Assert.That(read.Cases.Select(item => item.Title), Is.EqualTo(new[] { "Refund a card payment in full" }));
            Assert.That(read.Cases.Select(item => item.Outcome), Is.EqualTo(new[] { ReleaseCaseOutcome.PASSED }));
            Assert.That(read.Cases.Select(item => item.RunId), Is.EqualTo(new Guid?[] { run.Id }));
            Assert.That(read.Cases.Select(item => item.RunKey), Is.EqualTo(new[] { run.Key }));
            Assert.That(read.Cases.Select(item => item.ExecutedBy?.Id), Is.EqualTo(new Guid?[] { World.Member.Id }));
            Assert.That(read.Cases.Select(item => item.ExecutedAt), Is.EqualTo(new DateTimeOffset?[] { doneAt }));
            Assert.That(counts.Linked, Is.EqualTo(1), "linked");
            Assert.That(counts.Passed, Is.EqualTo(1), "passed");
            Assert.That(counts.CaseIds, Is.EqualTo(new[] { testCase.Id }));
        });
    }

    [Test, Category("AC17"), Category("TP-032")]
    public async Task Should_Answer404_When_TheReaderOrTheIssueIsOfAnotherCompanyOrProject()
    {
        var testCase = await ReleaseCaseCreateAsync("Refund a card payment in full");
        var key = await VerdictDoneAsync("Staff refund list", Payments);
        await ReleaseCaseLinkAsync(key, testCase);
        await CutAsync(Release);
        var other = await Flow.StackAsync("Ops", "1.0.0", inOtherProject: true);
        var otherKey = await ReleaseCaseOtherTaskAsync("Rotate the logs");
        await InAsync(otherKey, other);
        await CutAsync(other.Release);
        var elsewhere = await ReleaseCaseOtherProjectMemberAsync();

        var member = await MemberCases.CasesRawAsync(Release, key, Cancellation);
        var assistant = await CasesAs(World.MemberAssistant).CasesRawAsync(Release, key, Cancellation);
        var anonymous = await new ReleaseCaseClient(Api, string.Empty).CasesRawAsync(Release, key, Cancellation);
        var noGrant = await CasesAs(World.NoGrant).CasesRawAsync(Release, key, Cancellation);
        var outsider = await CasesAs(World.Outsider).CasesRawAsync(Release, key, Cancellation);
        var otherProjectOnly = await CasesAs(elsewhere).CasesRawAsync(Release, key, Cancellation);
        var otherProjectsIssue = await MemberCases.CasesRawAsync(Release, otherKey, Cancellation);
        var otherProjectsRelease = await MemberCases.CasesRawAsync(other.Release, key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(member.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"the project's Member: {member.Content}");
            Assert.That(assistant.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"the Member's assistant: {assistant.Content}");
            Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "no token");
            Assert.That(noGrant.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"no grant: {noGrant.Content}");
            Assert.That(outsider.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"another company: {outsider.Content}");
            Assert.That(
                otherProjectOnly.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"another project only: {otherProjectOnly.Content}");
            Assert.That(
                otherProjectsIssue.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"another project's issue: {otherProjectsIssue.Content}");
            Assert.That(
                otherProjectsRelease.StatusCode,
                Is.EqualTo(HttpStatusCode.NotFound),
                $"another project's release: {otherProjectsRelease.Content}");
        });
    }
}
