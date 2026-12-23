using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// Closing a finding without logging it, and reopening one (spec <c>docs/specs/2026-12-20-findings-design.md</c>; scenarios TP-046–TP-052 of
/// <c>docs/test-plans/046-findings.md</c>; expected values are TD2's cases, <c>docs/test-cases/046-findings.md</c>).
/// </summary>
public sealed class FindingRulingTests : LogFindingTest
{
    [Test, Category("AC9"), Category("AC10"), Category("TP-046")]
    public async Task Should_CommentTheRulingOnTheIssue_When_AQuestionIsClosedAsNotABug()
    {
        const string Reason = "A zero refund voids the authorisation; that is intended.";
        var bug = await LogRecordF1Async();
        var question = await LogRecordF2Async();

        var noNote = await MemberFindings.CloseRawAsync(
            question.Id, LogFindingBodies.Close("NOT_A_BUG", question.RowVersion), Cancellation);
        var closed = await MemberFindings.CloseAsync(
            question.Id, LogFindingBodies.Close("NOT_A_BUG", question.RowVersion, Reason), Cancellation);
        var ruled = await LogCommentsAsync(Shop.Story);
        var closedBug = await MemberFindings.CloseAsync(
            bug.Id, LogFindingBodies.Close("NOT_A_BUG", bug.RowVersion, "By design."), Cancellation);

        var comments = await LogCommentsAsync(Shop.Story);
        Assert.That(noNote.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), noNote.Content);
        Assert.That(ApiClient.ErrorFields(noNote), Does.Contain("note"), noNote.Content);
        Assert.That(ruled, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(closed.Status, Is.EqualTo(FindingStatus.CLOSED));
            Assert.That(closed.CloseReason, Is.EqualTo(FindingCloseReason.NOT_A_BUG));
            Assert.That(closed.ClosedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(closed.CloseNote, Is.EqualTo(Reason));
            Assert.That(
                LogFindingTexts.Lines(ruled[0]),
                Is.EqualTo(new[] { "Finding 2 of Backend 2.4.0 ruled not a bug.", Reason }));
            Assert.That(closedBug.Status, Is.EqualTo(FindingStatus.CLOSED));
            Assert.That(comments, Is.EqualTo(ruled), "a bug closed so posts no comment");
        });
    }

    [Test, Category("AC10"), Category("TP-047")]
    public async Task Should_KeepTheFindingAndItsFiles_When_ClosedAsCannotReproduce()
    {
        const string Note = "Refunded 512.00 EUR twice; an approver was asked both times.";
        var recorded = await LogRecordF1Async();
        await NoraAssistantFindings.NoteAsync(recorded.Id, "seen again", Cancellation);
        var finding = await MemberFindings.GetAsync(recorded.Id, Cancellation);

        var absent = await MemberFindings.CloseRawAsync(
            finding.Id, LogFindingBodies.Close("CANNOT_REPRODUCE", finding.RowVersion), Cancellation);
        var blank = await MemberFindings.CloseRawAsync(
            finding.Id, LogFindingBodies.Close("CANNOT_REPRODUCE", finding.RowVersion, "   "), Cancellation);
        await MemberFindings.CloseAsync(
            finding.Id, LogFindingBodies.Close("CANNOT_REPRODUCE", finding.RowVersion, Note), Cancellation);

        var read = await MemberFindings.GetAsync(finding.Id, Cancellation);
        var screenshot = read.Attachments.Single(file => file.Filename == "refund-total.png").Id;
        var log = read.Attachments.Single(file => file.Filename == "api.log").Id;
        var image = await MemberFindings.FileRawAsync(finding.Id, screenshot, Cancellation);
        var text = await MemberFindings.FileRawAsync(finding.Id, log, Cancellation);
        var audited = await LogAuditAsync("release.finding_closed");
        Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), absent.Content);
        Assert.That(ApiClient.ErrorFields(absent), Does.Contain("note"), absent.Content);
        Assert.That(blank.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), blank.Content);
        Assert.That(ApiClient.ErrorFields(blank), Does.Contain("note"), blank.Content);
        Assert.Multiple(() =>
        {
            Assert.That(read.Status, Is.EqualTo(FindingStatus.CLOSED));
            Assert.That(read.CloseReason, Is.EqualTo(FindingCloseReason.CANNOT_REPRODUCE));
            Assert.That(read.CloseNote, Is.EqualTo(Note));
            Assert.That(read.Notes.Select(note => note.Body), Is.EqualTo(new[] { "seen again" }));
            Assert.That(image.Content, Is.EqualTo(Screenshot));
            Assert.That(text.Content, Is.EqualTo(Log));
            Assert.That(audited.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id }));
        });
    }

    [Test, Category("AC10"), Category("TP-048")]
    public async Task Should_RefuseADuplicate_When_ItNamesItselfOrADuplicate()
    {
        var four = await LogRecordFourAsync();
        var third = await MemberFindings.CloseAsync(
            four.F3.Id, LogFindingBodies.Close("DUPLICATE", four.F3.RowVersion, duplicateOfId: four.F1.Id), Cancellation);
        var version = four.F4.RowVersion;

        var ofItself = await MemberFindings.CloseRawAsync(
            four.F4.Id, LogFindingBodies.Close("DUPLICATE", version, duplicateOfId: four.F4.Id), Cancellation);
        var ofADuplicate = await MemberFindings.CloseRawAsync(
            four.F4.Id, LogFindingBodies.Close("DUPLICATE", version, duplicateOfId: four.F3.Id), Cancellation);
        var noTarget = await MemberFindings.CloseRawAsync(
            four.F4.Id, LogFindingBodies.Close("DUPLICATE", version), Cancellation);
        var strayTarget = await MemberFindings.CloseRawAsync(
            four.F4.Id, LogFindingBodies.Close("NOT_A_BUG", version, "By design.", four.F1.Id), Cancellation);
        var stillOpen = await MemberFindings.GetAsync(four.F4.Id, Cancellation);
        var fourth = await MemberFindings.CloseAsync(
            four.F4.Id, LogFindingBodies.Close("DUPLICATE", version, duplicateOfId: four.F1.Id), Cancellation);

        var notATarget = new LogFindingAnswer(HttpStatusCode.UnprocessableEntity, "not-a-duplicate-target");
        Assert.That(noTarget.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), noTarget.Content);
        Assert.That(ApiClient.ErrorFields(noTarget), Does.Contain("duplicateOfId"), noTarget.Content);
        Assert.That(strayTarget.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), strayTarget.Content);
        Assert.That(ApiClient.ErrorFields(strayTarget), Does.Contain("duplicateOfId"), strayTarget.Content);
        Assert.Multiple(() =>
        {
            Assert.That(third.CloseReason, Is.EqualTo(FindingCloseReason.DUPLICATE));
            Assert.That(third.DuplicateOf?.Number, Is.EqualTo(1));
            Assert.That(LogFindingAnswer.Of(ofItself), Is.EqualTo(notATarget), ofItself.Content);
            Assert.That(LogFindingAnswer.Of(ofADuplicate), Is.EqualTo(notATarget), ofADuplicate.Content);
            Assert.That(stillOpen.Status, Is.EqualTo(FindingStatus.OPEN));
            Assert.That(fourth.Status, Is.EqualTo(FindingStatus.CLOSED));
            Assert.That(fourth.DuplicateOf?.Number, Is.EqualTo(1));
        });
    }

    [Test, Category("AC10"), Category("TP-049")]
    public async Task Should_OpenAClosedFindingThatCanBeLogged_When_ItIsReopened()
    {
        var recorded = await LogRecordF3Async();
        await MemberFindings.NoteAsync(recorded.Id, "seen again", Cancellation);
        var finding = await MemberFindings.GetAsync(recorded.Id, Cancellation);
        var closed = await MemberFindings.CloseAsync(
            finding.Id,
            LogFindingBodies.Close("CANNOT_REPRODUCE", finding.RowVersion, "The footer reads 2026 now."),
            Cancellation);

        var reopened = await MemberFindings.ReopenAsync(finding.Id, closed.RowVersion, Cancellation);
        var audited = await LogAuditAsync("release.finding_reopened");
        var logged = await MemberFindings.LogAsync(finding.Id, LogFindingBodies.NewBug(reopened.RowVersion), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(reopened.Status, Is.EqualTo(FindingStatus.OPEN));
            Assert.That(reopened.CloseReason, Is.Null);
            Assert.That(reopened.ClosedBy, Is.Null);
            Assert.That(reopened.ClosedAt, Is.Null);
            Assert.That(reopened.CloseNote, Is.Null);
            Assert.That(reopened.Notes.Select(note => note.Body), Is.EqualTo(new[] { "seen again" }));
            Assert.That(audited.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id }));
            Assert.That(logged.Status, Is.EqualTo(FindingStatus.LOGGED));
            Assert.That(logged.Outcome, Is.EqualTo(FindingOutcome.NEW_BUG));
        });
    }

    [Test, Category("AC10"), Category("TP-050")]
    public async Task Should_ReopenOnlyAnAlreadyKnownOrDeletedBug_When_AFindingIsLogged()
    {
        var four = await LogRecordFourAsync();
        var known = await MemberFindings.LogAsync(
            four.F1.Id, LogFindingBodies.Existing(four.F1.RowVersion, Shop.Skipped), Cancellation);
        var live = await MemberFindings.LogAsync(four.F3.Id, LogFindingBodies.NewBug(four.F3.RowVersion), Cancellation);
        var returned = await MemberFindings.LogAsync(four.F4.Id, LogFindingBodies.StillFails(four.F4.RowVersion), Cancellation);
        var fifth = await LogRecordAsync(LogFindingBodies.Bug("The fee is shown twice", Shop.Story));
        var bugKey = (await MemberFindings.LogAsync(fifth.Id, LogFindingBodies.NewBug(fifth.RowVersion), Cancellation)).IssueKey!;
        var deleted = await Api.Issues(World.Manager.Token).DeleteRawAsync(bugKey, Cancellation);
        var orphaned = await MemberFindings.GetAsync(fifth.Id, Cancellation);

        var fromKnown = await MemberFindings.ReopenAsync(known.Id, known.RowVersion, Cancellation);
        var fromDeleted = await MemberFindings.ReopenAsync(orphaned.Id, orphaned.RowVersion, Cancellation);
        var before = await LogStateAsync(live.Id, returned.Id, four.F2.Id);
        var onLive = await MemberFindings.ReopenRawAsync(live.Id, live.RowVersion, Cancellation);
        var onReturned = await MemberFindings.ReopenRawAsync(returned.Id, returned.RowVersion, Cancellation);
        var onOpen = await MemberFindings.ReopenRawAsync(four.F2.Id, four.F2.RowVersion, Cancellation);

        var after = await LogStateAsync(live.Id, returned.Id, four.F2.Id);
        var comments = await LogCommentsAsync(Shop.Skipped);
        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { fromKnown, fromDeleted }.Select(
                    read => (read.Status, read.Outcome, read.IssueKey, read.VerifiedBy, read.VerifiedAt)),
                Is.All.EqualTo(
                    (FindingStatus.OPEN, (FindingOutcome?)null, (string?)null, (UserRef?)null, (DateTimeOffset?)null)));
            Assert.That(comments, Has.Count.EqualTo(1), "what the log wrote stays");
            Assert.That(LogFindingAnswer.Of(onLive), Is.EqualTo(LogFindingAnswer.NotOpen), onLive.Content);
            Assert.That(LogFindingAnswer.Of(onReturned), Is.EqualTo(LogFindingAnswer.NotOpen), onReturned.Content);
            Assert.That(LogFindingAnswer.Of(onOpen), Is.EqualTo(LogFindingAnswer.NotOpen), onOpen.Content);
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC11"), Category("AC18"), Category("TP-051")]
    public async Task Should_LetNoTokenCloseOrReopenAndShowStrangersNothing_When_TheyAsk()
    {
        var open = await LogRecordF1Async();
        var third = await LogRecordF3Async();
        var closed = await MemberFindings.CloseAsync(
            third.Id,
            LogFindingBodies.Close("CANNOT_REPRODUCE", third.RowVersion, "The footer reads 2026 now."),
            Cancellation);
        var inApp = FindingsWith(await LogProductAiAsync("nora-app", "IN_APP_ASSISTANT"));
        var agent = FindingsWith(await LogProductAiAsync("nora-srv", "SERVER_AGENT"));
        var before = await LogStateAsync(open.Id, closed.Id);

        var byAssistant = await LogDecisionsAsync(NoraAssistantFindings, open, closed);
        var byInApp = await LogDecisionsAsync(inApp, open, closed);
        var byAgent = await LogDecisionsAsync(agent, open, closed);
        var byCi = await LogDecisionsAsync(FindingsAs(World.Ci), open, closed);
        var byOutsider = await LogDecisionsAsync(FindingsAs(World.Outsider), open, closed);
        var byNoGrant = await LogDecisionsAsync(FindingsAs(World.NoGrant), open, closed);

        var after = await LogStateAsync(open.Id, closed.Id);
        var personRequired = new LogFindingAnswer(HttpStatusCode.Forbidden, "person-required");
        Assert.Multiple(() =>
        {
            Assert.That(byAssistant, Is.EqualTo(new LogFindingDecisions(personRequired, personRequired)));
            Assert.That(
                new[] { byInApp, byAgent, byCi }.Select(by => (by.Close.Status, by.Reopen.Status)),
                Is.All.EqualTo((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)),
                "the in-app assistant, the server agent and CI");
            Assert.That(
                new[] { byOutsider, byNoGrant }.Select(by => (by.Close.Status, by.Reopen.Status)),
                Is.All.EqualTo((HttpStatusCode.NotFound, HttpStatusCode.NotFound)),
                "another company and no grant");
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC13"), Category("AC5"), Category("TP-052")]
    public async Task Should_CloseReopenAndNote_When_TheReleaseHasClosed()
    {
        var logged = await LogRecordF1Async();
        var third = await LogRecordF3Async();
        await LogCloseTheReleaseAsync();

        var closed = await MemberFindings.CloseAsync(
            third.Id,
            LogFindingBodies.Close("CANNOT_REPRODUCE", third.RowVersion, "The footer reads 2026 now."),
            Cancellation);
        await MemberFindings.NoteAsync(third.Id, "checked again after the close", Cancellation);
        var noted = await MemberFindings.GetAsync(third.Id, Cancellation);
        var reopened = await MemberFindings.ReopenAsync(third.Id, noted.RowVersion, Cancellation);
        var asNew = await MemberFindings.LogAsync(logged.Id, LogFindingBodies.NewBug(logged.RowVersion), Cancellation);
        await MemberFindings.NoteAsync(logged.Id, "confirmed", Cancellation);

        var read = await MemberFindings.GetAsync(logged.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(closed.Status, Is.EqualTo(FindingStatus.CLOSED));
            Assert.That(noted.Notes.Select(note => note.Body), Is.EqualTo(new[] { "checked again after the close" }));
            Assert.That(reopened.Status, Is.EqualTo(FindingStatus.OPEN));
            Assert.That(asNew.Status, Is.EqualTo(FindingStatus.LOGGED));
            Assert.That(read.Notes.Select(note => note.Body), Is.EqualTo(new[] { "confirmed" }));
        });
    }
}
