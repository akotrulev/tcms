using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// Verifying a finding, which is logging it (spec <c>docs/specs/2026-12-20-findings-design.md</c>; scenarios TP-029–TP-045 of
/// <c>docs/test-plans/046-findings.md</c>; expected values are TD2's cases, <c>docs/test-cases/046-findings.md</c>).
/// </summary>
public sealed class FindingLogTests : LogFindingTest
{
    [Test, Category("AC12"), Category("AC10"), Category("TP-029")]
    public async Task Should_RefuseALogAnUpdateAndAClose_When_TheFindingIsNotOpen()
    {
        var four = await LogRecordFourAsync();
        var logged = await MemberFindings.LogAsync(four.F1.Id, LogFindingBodies.NewBug(four.F1.RowVersion), Cancellation);
        var closed = await MemberFindings.CloseAsync(
            four.F3.Id,
            LogFindingBodies.Close("CANNOT_REPRODUCE", four.F3.RowVersion, "The footer reads 2026 now."),
            Cancellation);
        var before = await LogStateAsync(logged.Id, closed.Id);

        var onLogged = await LogRefusedThriceAsync(logged, LogFindingBodies.F1(Shop.Story, TestId));
        var onClosed = await LogRefusedThriceAsync(closed, LogFindingBodies.F3());

        var after = await LogStateAsync(logged.Id, closed.Id);
        Assert.Multiple(() =>
        {
            Assert.That(onLogged, Is.EqualTo(Enumerable.Repeat(LogFindingAnswer.NotOpen, 3)), "logged");
            Assert.That(onClosed, Is.EqualTo(Enumerable.Repeat(LogFindingAnswer.NotOpen, 3)), "closed");
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC9"), Category("TP-030")]
    public async Task Should_RefuseTheLog_When_TheFindingIsACompleteQuestion()
    {
        var question = await LogRecordF2Async();
        var before = await LogStateAsync(question.Id);

        var response = await MemberFindings.LogRawAsync(question.Id, LogFindingBodies.NewBug(question.RowVersion), Cancellation);

        var after = await LogStateAsync(question.Id);
        Assert.Multiple(() =>
        {
            Assert.That(question.Missing, Is.Empty, "the question is complete");
            Assert.That(
                LogFindingAnswer.Of(response),
                Is.EqualTo(new LogFindingAnswer(HttpStatusCode.UnprocessableEntity, "finding-question")),
                response.Content);
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC2"), Category("TP-031")]
    public async Task Should_RefuseTheLogAndNameTheParts_When_TheReportIsIncomplete()
    {
        var recorded = await LogRecordF1Async();
        var update = LogFindingBodies.Update(LogFindingBodies.F1(Shop.Story, TestId), recorded.RowVersion)
            .Without("account")
            .Without("decidedBy");
        var incomplete = await MemberFindings.UpdateAsync(recorded.Id, update, Cancellation);
        var before = await LogStateAsync(recorded.Id);

        var response = await MemberFindings.LogRawAsync(recorded.Id, LogFindingBodies.NewBug(incomplete.RowVersion), Cancellation);

        var after = await LogStateAsync(recorded.Id);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(incomplete.Missing, Is.EqualTo(new[] { FindingMissing.ACCOUNT, FindingMissing.DECIDED_BY }));
            Assert.That(problem.Type, Is.EqualTo("finding-incomplete"), response.Content);
            Assert.That(problem.Detail, Does.Contain("account").IgnoreCase);
            Assert.That(problem.Detail, Does.Contain("decid").IgnoreCase);
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC7"), Category("AC13"), Category("TP-032")]
    public async Task Should_RefuseStillFails_When_TheReleaseIsClosed()
    {
        var finding = await LogRecordF4Async();
        await LogCloseTheReleaseAsync();
        var before = await LogStateAsync(finding.Id);

        var response = await MemberFindings.LogRawAsync(finding.Id, LogFindingBodies.StillFails(finding.RowVersion), Cancellation);

        var after = await LogStateAsync(finding.Id);
        var read = await MemberFindings.GetAsync(finding.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                LogFindingAnswer.Of(response),
                Is.EqualTo(new LogFindingAnswer(HttpStatusCode.UnprocessableEntity, "release-frozen")),
                response.Content);
            Assert.That(read.Status, Is.EqualTo(FindingStatus.OPEN));
            Assert.That(read.Returnable, Is.False);
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC7"), Category("TP-033")]
    public async Task Should_RefuseStillFails_When_TheFoundInIssueIsNoBugCountedForTesting()
    {
        var counted = await LogRecordF4Async();
        var nowhere = await LogRecordAsync(LogFindingBodies.Bug("A total nobody owns", null));
        var onATask = await LogRecordAsync(LogFindingBodies.Bug("The endpoint answers twice", Shop.Task));
        var onAStory = await LogRecordAsync(LogFindingBodies.Bug("The page forgets the amount", Shop.Story));
        var onAnUncountedBug = await LogRecordAsync(LogFindingBodies.Bug("Half a cent is lost", Shop.UncountedBug));

        var returns = await LogReturnsAsync(nowhere, onATask, onAStory, onAnUncountedBug);

        var control = await MemberFindings.GetAsync(counted.Id, Cancellation);
        var verdicts = await LogCheckCountAsync();
        Assert.Multiple(() =>
        {
            Assert.That(
                returns,
                Is.EqualTo(Enumerable.Repeat(
                    new LogFindingReturn(false, HttpStatusCode.UnprocessableEntity, "not-returnable"), 4)),
                "no found-in issue, a task, a story, a bug not counted");
            Assert.That(control.Returnable, Is.True, "the counted bug");
            Assert.That(verdicts, Is.Zero);
        });
    }

    [Test, Category("AC8"), Category("TP-034")]
    public async Task Should_RefuseAlreadyKnown_When_TheIssueIsAnEpicDoneOrNotTheProjects()
    {
        var elsewhere = await LogFileElsewhereAsync("Transfers in the other project");
        var finding = await LogRecordF1Async();
        var before = await LogStateAsync(finding.Id);

        var epic = await MemberFindings.LogRawAsync(finding.Id, LogFindingBodies.Existing(finding.RowVersion, Shop.Epic), Cancellation);
        var done = await MemberFindings.LogRawAsync(finding.Id, LogFindingBodies.Existing(finding.RowVersion, Shop.Banner), Cancellation);
        var other = await MemberFindings.LogRawAsync(finding.Id, LogFindingBodies.Existing(finding.RowVersion, elsewhere), Cancellation);
        var unknown = await MemberFindings.LogRawAsync(
            finding.Id, LogFindingBodies.Existing(finding.RowVersion, Shop.Unknown), Cancellation);

        var after = await LogStateAsync(finding.Id);
        var notOpenIssue = new LogFindingAnswer(HttpStatusCode.UnprocessableEntity, "issue-not-open");
        Assert.Multiple(() =>
        {
            Assert.That(LogFindingAnswer.Of(epic), Is.EqualTo(notOpenIssue), epic.Content);
            Assert.That(LogFindingAnswer.Of(done), Is.EqualTo(notOpenIssue), done.Content);
            Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), other.Content);
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), unknown.Content);
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC6"), Category("TP-035")]
    public async Task Should_CreateALinkedBugWithTheChosenFields_When_LoggedAsANewBug()
    {
        var cited = await LogRecordF1Async();
        var renamed = await LogRecordAsync(LogFindingBodies.Bug("The approver is not asked", Shop.Story, "HIGH"));
        var onATask = await LogRecordAsync(LogFindingBodies.Bug("The endpoint answers twice", Shop.Task, "HIGH"));
        var noEpic = await LogRecordAsync(LogFindingBodies.Bug("The receipt shows no total", Shop.Receipt));
        var nowhere = await LogRecordF3Async();
        var storyHistory = await LogHistoryCountAsync(Shop.Story);

        var (logged, bug) = await LogNewBugAsync(cited, LogFindingBodies.NewBug(cited.RowVersion, Backend.Stack, Payments));
        var (_, asSent) = await LogNewBugAsync(
            renamed,
            LogFindingBodies.NewBug(renamed.RowVersion).With("title", "Second approver missing").With("priority", "CRITICAL"));
        var (_, fromATask) = await LogNewBugAsync(onATask, LogFindingBodies.NewBug(onATask.RowVersion));
        var (_, withoutEpic) = await LogNewBugAsync(noEpic, LogFindingBodies.NewBug(noEpic.RowVersion));
        var (_, withoutFoundIn) = await LogNewBugAsync(nowhere, LogFindingBodies.NewBug(nowhere.RowVersion));

        var verdicts = await LogCheckCountAsync();
        var audited = await LogAuditAsync("release.finding_logged");
        var storyHistoryAfter = await LogHistoryCountAsync(Shop.Story);
        var bugHistory = await LogHistoryCountAsync(bug.Key);
        Assert.Multiple(() =>
        {
            Assert.That(
                LogFindingBugShape.Of(bug),
                Is.EqualTo(new LogFindingBugShape(
                    "Bug", LogFindingBodies.F1Title, Priority.HIGH, Backend.Stack, Payments, Shop.Epic, false, false, false)));
            Assert.That(bug.Suggested, Does.Not.Contain(SortingField.AREA), "a person chose the area");
            Assert.That(
                LogFindingBugShape.Of(asSent),
                Is.EqualTo(new LogFindingBugShape(
                    "Bug", "Second approver missing", Priority.CRITICAL, null, null, Shop.Epic, false, false, false)));
            Assert.That(
                LogFindingBugShape.Of(fromATask),
                Is.EqualTo(new LogFindingBugShape(
                    "Bug", "The endpoint answers twice", Priority.HIGH, null, null, Shop.Epic, false, false, false)));
            Assert.That(
                LogFindingBugShape.Of(withoutEpic),
                Is.EqualTo(new LogFindingBugShape(
                    "Bug", "The receipt shows no total", Priority.MEDIUM, null, null, null, false, false, false)));
            Assert.That(
                LogFindingBugShape.Of(withoutFoundIn),
                Is.EqualTo(new LogFindingBugShape(
                    "Bug", LogFindingBodies.F3Title, Priority.LOW, null, null, null, false, false, false)));
            Assert.That(logged.Status, Is.EqualTo(FindingStatus.LOGGED));
            Assert.That(logged.Outcome, Is.EqualTo(FindingOutcome.NEW_BUG));
            Assert.That(logged.IssueKey, Is.EqualTo(bug.Key));
            Assert.That(logged.VerifiedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(logged.VerifiedAt, Is.EqualTo(TargetNow).Within(TimeSpan.FromSeconds(1)));
            Assert.That(verdicts, Is.Zero, "no verdict");
            Assert.That(audited.Select(row => row.ActorUserId), Is.EqualTo(Enumerable.Repeat<Guid?>(World.Member.Id, 5)));
            Assert.That(storyHistoryAfter, Is.GreaterThan(storyHistory), "history on the found-in issue");
            Assert.That(bugHistory, Is.Positive, "history on the bug");
        });
    }

    [Test, Category("AC7"), Category("TP-036")]
    public async Task Should_FailTheFoundInBugAndSendItBack_When_ItStillFails()
    {
        var four = await LogRecordFourAsync();
        var run = await LogFinishTheRunAsync();
        var read = await MemberFindings.GetAsync(four.F4.Id, Cancellation);
        var seen = (await VerdictHistoryAsync(Shop.Bug)).Select(verdict => (Guid?)verdict.Id).FirstOrDefault();
        await ManagerVerdicts.RecordAsync(Release, Shop.Bug, VerdictBodies.Passed(seen), Cancellation);
        var before = await LogStateAsync(read.Id);

        var stale = await MemberFindings.LogRawAsync(read.Id, LogFindingBodies.StillFails(read.RowVersion, seen), Cancellation);
        var unchanged = await LogStateAsync(read.Id);
        var current = (await VerdictHistoryAsync(Shop.Bug))[0].Id;
        var logged = await MemberFindings.LogAsync(read.Id, LogFindingBodies.StillFails(read.RowVersion, current), Cancellation);

        var verdict = (await VerdictHistoryAsync(Shop.Bug))[0];
        var bug = await LogIssueAsync(Shop.Bug);
        var working = await LogWorkingStatusAsync();
        var issues = await LogIssueCountAsync();
        Assert.Multiple(() =>
        {
            Assert.That(read.Returnable, Is.True);
            Assert.That(
                LogFindingAnswer.Of(stale),
                Is.EqualTo(new LogFindingAnswer(HttpStatusCode.Conflict, "check-changed")),
                stale.Content);
            Assert.That(unchanged, Is.EqualTo(before), "a stale replaces writes nothing");
            Assert.That(verdict.Result, Is.EqualTo(TestVerdictResult.FAIL));
            Assert.That(verdict.Checked, Is.EqualTo(CheckedSurface.SCREEN));
            Assert.That(verdict.Note, Does.Contain("Finding 4: Split payment refund total is wrong"));
            Assert.That(verdict.Note, Does.Contain("The total reads 45.00 EUR."));
            Assert.That(verdict.FindingId, Is.EqualTo(four.F4.Id));
            Assert.That(verdict.FindingNumber, Is.EqualTo(4));
            Assert.That(verdict.RunId, Is.EqualTo(run.Id));
            Assert.That(bug.Status.Id, Is.EqualTo(working), "the card is back in Working");
            Assert.That(issues, Is.EqualTo(before.Issues), "no issue is created");
            Assert.That(logged.Status, Is.EqualTo(FindingStatus.LOGGED));
            Assert.That(logged.Outcome, Is.EqualTo(FindingOutcome.RETURNED));
            Assert.That(logged.IssueKey, Is.EqualTo(Shop.Bug));
        });
    }

    [Test, Category("AC8"), Category("TP-037")]
    public async Task Should_CommentTheReportOnTheIssue_When_LoggedAsAlreadyKnown()
    {
        var finding = await LogRecordF1Async();
        var issues = await LogIssueCountAsync();

        var logged = await MemberFindings.LogAsync(
            finding.Id, LogFindingBodies.Existing(finding.RowVersion, Shop.Skipped), Cancellation);

        var comments = await LogCommentsAsync(Shop.Skipped);
        var issuesAfter = await LogIssueCountAsync();
        var screenshot = finding.Attachments.Single(file => file.Filename == "refund-total.png").Id;
        var log = finding.Attachments.Single(file => file.Filename == "api.log").Id;
        Assert.That(comments, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(LogFindingTexts.FirstLine(comments[0]), Is.EqualTo(LogFindingTexts.SeenAgain));
            Assert.That(
                LogFindingTexts.UnderFirstLine(comments[0]),
                Is.EqualTo(LogFindingTexts.FirstBug(Shop.Story, screenshot, log)));
            Assert.That(issuesAfter, Is.EqualTo(issues), "no new issue");
            Assert.That(logged.Status, Is.EqualTo(FindingStatus.LOGGED));
            Assert.That(logged.Outcome, Is.EqualTo(FindingOutcome.EXISTING));
            Assert.That(logged.IssueKey, Is.EqualTo(Shop.Skipped));
            Assert.That(logged.VerifiedBy?.Id, Is.EqualTo(World.Member.Id));
        });
    }

    [Test, Category("AC6"), Category("TP-038")]
    public async Task Should_DescribeTheBugWithTheReportsSections_When_LoggedWithFilesAndWithNone()
    {
        var withFiles = await LogRecordF1Async();
        await LogRecordF2Async();
        var withoutFiles = await LogRecordF3Async();

        var (_, first) = await LogNewBugAsync(withFiles, LogFindingBodies.NewBug(withFiles.RowVersion));
        var (_, third) = await LogNewBugAsync(withoutFiles, LogFindingBodies.NewBug(withoutFiles.RowVersion));

        var screenshot = withFiles.Attachments.Single(file => file.Filename == "refund-total.png").Id;
        var log = withFiles.Attachments.Single(file => file.Filename == "api.log").Id;
        Assert.Multiple(() =>
        {
            Assert.That(
                LogFindingTexts.Normalized(first.Description),
                Is.EqualTo(LogFindingTexts.FirstBug(Shop.Story, screenshot, log)),
                "an image, another file and a found-in key");
            Assert.That(
                LogFindingTexts.Normalized(third.Description),
                Is.EqualTo(LogFindingTexts.ThirdBug()),
                "no file and no found-in issue");
        });
    }

    [Test, Category("AC8"), Category("TP-039")]
    public async Task Should_ListWhatMayBeTheSameDefect_When_SimilarIsRead()
    {
        var source = await LogRecordAsync(LogFindingBodies.Bug("Refund above the limit is sent twice", Shop.Story));
        var sent = (await MemberFindings.LogAsync(source.Id, LogFindingBodies.NewBug(source.RowVersion), Cancellation)).IssueKey;
        var finding = await LogRecordAsync(LogFindingBodies.F1(Shop.Story, TestId).With("sameAsKey", Shop.Slow));
        var question = await LogRecordF2Async();

        var first = await MemberFindings.SimilarAsync(finding.Id, Cancellation);
        await LogFileOpenAsync(
            "Second approver case 1",
            "Second approver case 2",
            "Second approver case 3",
            "Second approver case 4",
            "Second approver case 5",
            "Second approver case 6",
            "Second approver case 7");
        var capped = await MemberFindings.SimilarAsync(finding.Id, Cancellation);
        var operators = await LogRecordAsync(LogFindingBodies.Bug("a & | ! ( ) :* 'refund", Shop.Story));
        var harmless = await MemberFindings.SimilarRawAsync(operators.Id, Cancellation);
        var shortWords = await LogRecordAsync(LogFindingBodies.Bug("Is it on", Shop.Story));
        var noWords = await MemberFindings.SimilarAsync(shortWords.Id, Cancellation);
        await LogRecordAsync(LogFindingBodies.Bug("The fee is shown twice", Shop.Story));
        await LogRecordAsync(LogFindingBodies.Bug("The date is shown twice", Shop.Story));
        await LogRecordAsync(LogFindingBodies.Bug("The name is shown twice", Shop.Story));
        var crowded = await MemberFindings.SimilarAsync(finding.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                first.Issues.Select(issue => (issue.Key, issue.Title, issue.Reason)),
                Is.EqualTo(new[]
                {
                    (sent!, "Refund above the limit is sent twice", SimilarReason.SAME_SOURCE),
                    (Shop.Slow, "Payment confirmation is slow", SimilarReason.REPORTER),
                    (Shop.Skipped, "Second approver is skipped for transfers", SimilarReason.TITLE),
                }));
            Assert.That(first.Findings.Select(other => other.Id), Is.EqualTo(new[] { question.Id }), "without itself");
            Assert.That(capped.Issues, Has.Count.EqualTo(5));
            Assert.That(
                capped.Issues.Take(2).Select(issue => (issue.Key, issue.Reason)),
                Is.EqualTo(new[] { (sent!, SimilarReason.SAME_SOURCE), (Shop.Slow, SimilarReason.REPORTER) }));
            Assert.That(capped.Issues.Skip(2).Select(issue => issue.Reason), Is.All.EqualTo(SimilarReason.TITLE));
            Assert.That(harmless.StatusCode, Is.EqualTo(HttpStatusCode.OK), harmless.Content);
            Assert.That(
                noWords.Issues.Select(issue => (issue.Key, issue.Reason)),
                Is.EqualTo(new[] { (sent!, SimilarReason.SAME_SOURCE) }),
                "no word of three letters");
            Assert.That(crowded.Findings, Has.Count.EqualTo(5), "of six others");
        });
    }

    [Test, Category("AC12"), Category("TP-040")]
    public async Task Should_MakeOneBug_When_TwoPeopleLogTheSameFindingAtOnce()
    {
        var finding = await LogRecordF1Async();
        var issues = await LogIssueCountAsync();
        var body = LogFindingBodies.NewBug(finding.RowVersion);
        await using var held = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString,
            World.Company,
            finding.Id,
            "SELECT id FROM release_finding WHERE id = @run FOR UPDATE",
            Cancellation);

        var first = MemberFindings.LogRawAsync(finding.Id, body, Cancellation);
        var second = ManagerFindings.LogRawAsync(finding.Id, body, Cancellation);
        await held.AwaitWaitersAsync(2, Task.WhenAll(first, second), Cancellation);
        await held.CommitAsync(Cancellation);
        var responses = await Task.WhenAll(first, second);

        var issuesAfter = await LogIssueCountAsync();
        var read = await MemberFindings.GetAsync(finding.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                responses.Select(LogFindingAnswer.Of),
                Is.EquivalentTo(new[] { new LogFindingAnswer(HttpStatusCode.OK, null), LogFindingAnswer.NotOpen }));
            Assert.That(issuesAfter, Is.EqualTo(issues + 1), "exactly one bug");
            Assert.That(read.Status, Is.EqualTo(FindingStatus.LOGGED));
            Assert.That(read.IssueKey, Is.Not.Null);
        });
    }

    [Test, Category("AC12"), Category("TP-041")]
    public async Task Should_WriteNothing_When_ALogSendsAnOldRowVersion()
    {
        var cited = await LogRecordF1Async();
        var returnable = await LogRecordF4Async();
        await MemberFindings.UpdateAsync(
            cited.Id,
            LogFindingBodies.Update(LogFindingBodies.F1(Shop.Story, TestId), cited.RowVersion).With("actual", "Sent with no approver."),
            Cancellation);
        await MemberFindings.UpdateAsync(
            returnable.Id,
            LogFindingBodies.Update(LogFindingBodies.F4(Shop.Bug), returnable.RowVersion).With("actual", "The total reads 44.00 EUR."),
            Cancellation);
        var before = await LogStateAsync(cited.Id, returnable.Id);

        var asNew = await MemberFindings.LogRawAsync(cited.Id, LogFindingBodies.NewBug(cited.RowVersion), Cancellation);
        var asKnown = await MemberFindings.LogRawAsync(
            cited.Id, LogFindingBodies.Existing(cited.RowVersion, Shop.Skipped), Cancellation);
        var asReturned = await MemberFindings.LogRawAsync(
            returnable.Id, LogFindingBodies.StillFails(returnable.RowVersion), Cancellation);

        var after = await LogStateAsync(cited.Id, returnable.Id);
        var changed = new LogFindingAnswer(HttpStatusCode.Conflict, "finding-changed");
        Assert.Multiple(() =>
        {
            Assert.That(LogFindingAnswer.Of(asNew), Is.EqualTo(changed), asNew.Content);
            Assert.That(LogFindingAnswer.Of(asKnown), Is.EqualTo(changed), asKnown.Content);
            Assert.That(LogFindingAnswer.Of(asReturned), Is.EqualTo(changed), asReturned.Content);
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC13"), Category("TP-042")]
    public async Task Should_RuleAndLog_When_TheReleaseHasClosed()
    {
        var question = await LogRecordF2Async();
        var returnable = await LogRecordF4Async();
        await LogCloseTheReleaseAsync();
        var ruling = LogFindingBodies.Update(LogFindingBodies.F2(Shop.Story), question.RowVersion)
            .With("kind", "BUG")
            .With("expected", "A refund of 0.00 EUR is refused.")
            .With("decidedBy", "Ruling by Milo, 2026-12-23");

        var ruled = await MemberFindings.UpdateAsync(question.Id, ruling, Cancellation);
        var (asNew, bug) = await LogNewBugAsync(ruled, LogFindingBodies.NewBug(ruled.RowVersion));
        var asKnown = await MemberFindings.LogAsync(
            returnable.Id, LogFindingBodies.Existing(returnable.RowVersion, Shop.Slow), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ruled.Kind, Is.EqualTo(FindingKind.BUG));
            Assert.That(ruled.RuledBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(asNew.Status, Is.EqualTo(FindingStatus.LOGGED));
            Assert.That(asNew.Outcome, Is.EqualTo(FindingOutcome.NEW_BUG));
            Assert.That(bug.Type.Name, Is.EqualTo("Bug"));
            Assert.That(asKnown.Status, Is.EqualTo(FindingStatus.LOGGED));
            Assert.That(asKnown.Outcome, Is.EqualTo(FindingOutcome.EXISTING));
            Assert.That(asKnown.IssueKey, Is.EqualTo(Shop.Slow));
        });
    }

    [Test, Category("AC16"), Category("AC3"), Category("TP-043")]
    public async Task Should_ServeTheFindingsFilesOnTheBug_When_ADevelopersAssistantReadsIt()
    {
        var recorded = await LogRecordF1Async();
        var key = (await MemberFindings.LogAsync(recorded.Id, LogFindingBodies.NewBug(recorded.RowVersion), Cancellation)).IssueKey!;
        var screenshot = recorded.Attachments.Single(file => file.Filename == "refund-total.png").Id;
        var log = recorded.Attachments.Single(file => file.Filename == "api.log").Id;
        var developer = Api.IssueFiles(World.MemberAssistant.Token);
        var keeper = Api.IssueFiles(World.Manager.Token);

        var bug = await Api.Issues(World.MemberAssistant.Token).GetAsync(key, Cancellation);
        var image = await developer.ContentRawAsync(key, screenshot, null, Cancellation);
        var text = await developer.ContentRawAsync(key, log, null, Cancellation);
        var part = await developer.ContentRawAsync(key, log, "bytes=0-9", Cancellation);
        var removeImage = await keeper.RemoveRawAsync(key, screenshot, Cancellation);
        var removeLog = await keeper.RemoveRawAsync(key, log, Cancellation);
        var removeThroughFinding = await ManagerFindings.RemoveFileRawAsync(recorded.Id, log, Cancellation);
        var strangerOnBug = await Api.IssueFiles(World.Outsider.Token).ContentRawAsync(key, log, null, Cancellation);
        var strangerOnFinding = await FindingsAs(World.Outsider).FileRawAsync(recorded.Id, log, Cancellation);
        var imageAfter = await developer.ContentRawAsync(key, screenshot, null, Cancellation);
        var textAfter = await developer.ContentRawAsync(key, log, null, Cancellation);

        var logged = new LogFindingAnswer(HttpStatusCode.UnprocessableEntity, "finding-logged");
        Assert.Multiple(() =>
        {
            Assert.That(
                LogFindingTexts.Normalized(bug.Description),
                Is.EqualTo(LogFindingTexts.FirstBug(Shop.Story, screenshot, log)));
            Assert.That(
                bug.Attachments.Select(file => (file.Filename, file.CommentId, file.Url)),
                Is.EquivalentTo(new[]
                {
                    ("refund-total.png", (Guid?)null, $"/api/v1/issues/{key}/attachments/{screenshot:D}/content"),
                    ("api.log", (Guid?)null, $"/api/v1/issues/{key}/attachments/{log:D}/content"),
                }));
            Assert.That(image.StatusCode, Is.EqualTo(HttpStatusCode.OK), image.Content);
            Assert.That(image.Content, Is.EqualTo(Screenshot));
            Assert.That(text.StatusCode, Is.EqualTo(HttpStatusCode.OK), text.Content);
            Assert.That(text.Content, Is.EqualTo(Log));
            Assert.That(part.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent), part.Content);
            Assert.That(part.Content, Is.EqualTo("POST /refu"));
            Assert.That(LogFindingAnswer.Of(removeImage), Is.EqualTo(logged), removeImage.Content);
            Assert.That(LogFindingAnswer.Of(removeLog), Is.EqualTo(logged), removeLog.Content);
            Assert.That(LogFindingAnswer.Of(removeThroughFinding), Is.EqualTo(logged), removeThroughFinding.Content);
            Assert.That(strangerOnBug.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), strangerOnBug.Content);
            Assert.That(strangerOnFinding.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), strangerOnFinding.Content);
            Assert.That(imageAfter.Content, Is.EqualTo(Screenshot));
            Assert.That(textAfter.Content, Is.EqualTo(Log));
        });
    }

    [Test, Category("AC16"), Category("TP-044")]
    public async Task Should_ServeTheFindingsFiles_When_AnIssueWasFailedByItOrGivenItAsAlreadyKnown()
    {
        var ownLog = await LogDraftAsync(World.Member, "split.log", "text/plain", "split 90.00 total 45.00");
        var returned = await LogRecordAsync(LogFindingBodies.F4(Shop.Bug).With("draftIds", new[] { ownLog }));
        await MemberFindings.LogAsync(returned.Id, LogFindingBodies.StillFails(returned.RowVersion), Cancellation);
        var known = await LogRecordF1Async();
        await MemberFindings.LogAsync(known.Id, LogFindingBodies.Existing(known.RowVersion, Shop.Skipped), Cancellation);
        var split = returned.Attachments.Single().Id;
        var screenshot = known.Attachments.Single(file => file.Filename == "refund-total.png").Id;
        var log = known.Attachments.Single(file => file.Filename == "api.log").Id;
        var files = Api.IssueFiles(World.Member.Token);

        var failedIssue = await LogIssueAsync(Shop.Bug);
        var knownIssue = await LogIssueAsync(Shop.Skipped);
        var splitServed = await files.ContentRawAsync(Shop.Bug, split, null, Cancellation);
        var imageServed = await files.ContentRawAsync(Shop.Skipped, screenshot, null, Cancellation);
        var textServed = await files.ContentRawAsync(Shop.Skipped, log, null, Cancellation);
        var own = await LogDraftAsync(World.Member, "mine.log", "text/plain", "the issue's own file");
        await files.AttachAsync(Shop.Skipped, [own], Cancellation);
        var removed = await files.RemoveRawAsync(Shop.Skipped, own, Cancellation);

        var afterwards = await LogIssueAsync(Shop.Skipped);
        var onIssue = await files.ContentRawAsync(Shop.Skipped, log, null, Cancellation);
        var onFinding = await MemberFindings.FileRawAsync(known.Id, log, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(failedIssue.Attachments.Select(file => file.Filename), Is.EqualTo(new[] { "split.log" }));
            Assert.That(
                knownIssue.Attachments.Select(file => file.Filename),
                Is.EquivalentTo(new[] { "refund-total.png", "api.log" }));
            Assert.That(splitServed.Content, Is.EqualTo("split 90.00 total 45.00"));
            Assert.That(imageServed.Content, Is.EqualTo(Screenshot));
            Assert.That(textServed.Content, Is.EqualTo(Log));
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(
                afterwards.Attachments.Select(file => file.Filename),
                Is.EquivalentTo(new[] { "refund-total.png", "api.log" }));
            Assert.That(onIssue.Content, Is.EqualTo(Log));
            Assert.That(onFinding.StatusCode, Is.EqualTo(HttpStatusCode.OK), onFinding.Content);
        });
    }

    [Test, Category("AC11"), Category("AC18"), Category("TP-045")]
    public async Task Should_LetNoTokenVerifyAndShowStrangersNothing_When_TheyAskToLog()
    {
        var finding = await LogRecordF1Async();
        var inApp = FindingsWith(await LogProductAiAsync("nora-app", "IN_APP_ASSISTANT"));
        var agent = FindingsWith(await LogProductAiAsync("nora-srv", "SERVER_AGENT"));
        var body = LogFindingBodies.NewBug(finding.RowVersion);
        var before = await LogStateAsync(finding.Id);

        var byAssistant = await NoraAssistantFindings.LogRawAsync(finding.Id, body, Cancellation);
        var byInApp = await inApp.LogRawAsync(finding.Id, body, Cancellation);
        var byAgent = await agent.LogRawAsync(finding.Id, body, Cancellation);
        var byCi = await FindingsAs(World.Ci).LogRawAsync(finding.Id, body, Cancellation);
        var outsiderSimilar = await FindingsAs(World.Outsider).SimilarRawAsync(finding.Id, Cancellation);
        var outsiderLog = await FindingsAs(World.Outsider).LogRawAsync(finding.Id, body, Cancellation);
        var noGrantSimilar = await FindingsAs(World.NoGrant).SimilarRawAsync(finding.Id, Cancellation);
        var noGrantLog = await FindingsAs(World.NoGrant).LogRawAsync(finding.Id, body, Cancellation);
        var control = await MemberFindings.SimilarRawAsync(finding.Id, Cancellation);

        var after = await LogStateAsync(finding.Id);
        Assert.Multiple(() =>
        {
            Assert.That(
                LogFindingAnswer.Of(byAssistant),
                Is.EqualTo(new LogFindingAnswer(HttpStatusCode.Forbidden, "person-required")),
                byAssistant.Content);
            Assert.That(byInApp.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byInApp.Content);
            Assert.That(byAgent.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byAgent.Content);
            Assert.That(byCi.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byCi.Content);
            Assert.That(outsiderSimilar.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), outsiderSimilar.Content);
            Assert.That(outsiderLog.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), outsiderLog.Content);
            Assert.That(noGrantSimilar.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noGrantSimilar.Content);
            Assert.That(noGrantLog.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noGrantLog.Content);
            Assert.That(control.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a Member of the project: " + control.Content);
            Assert.That(after, Is.EqualTo(before));
        });
    }
}
