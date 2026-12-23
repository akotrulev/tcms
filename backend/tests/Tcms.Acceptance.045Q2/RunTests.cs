using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// Starting a run, its results and its files (spec <c>docs/specs/2026-12-20-runbooks-and-runs-design.md</c>, AC5–AC7, AC18 and AC4's new or
/// changed data; scenarios TP-015–024, TP-030, TP-031 and TP-033 of <c>docs/test-plans/045-runbooks-and-runs.md</c>). No run is finished.
/// </summary>
public sealed class RunTests : RunStartTest
{
    [Test, Category("AC5"), Category("TP-015")]
    public async Task Should_MakeTheStarterTheOwnerAndReadInTest_When_ARunStartsOnAnUnownedPart()
    {
        var refunds = await VerdictDoneAsync("Refund a card payment", Payments);
        var sessions = await VerdictDoneAsync("Delete stale sessions nightly");
        await CutAsync(Release);
        await RunStartSheetAsync(refunds);
        await RunStartSheetAsync(sessions);

        var payments = await RunStartAsync(NoraAssistantRuns);
        var noArea = await MemberRuns.StartAsync(Release, RunStartBodies.Start(null, 1), Cancellation);

        var areas = (await ContentsAsync(Release)).ReleaseAreas;
        var paymentsArea = areas.Single(area => area.AreaId == Payments);
        var unfiled = areas.Single(area => area.AreaId == null);
        var audit = await RunStartAuditAsync();
        Assert.Multiple(() =>
        {
            Assert.That((payments.Status, payments.Number), Is.EqualTo((RunbookRunStatus.RUNNING, 1)));
            Assert.That((noArea.Status, noArea.Number), Is.EqualTo((RunbookRunStatus.RUNNING, 1)));
            Assert.That(payments.Results, Is.Empty);
            Assert.That(paymentsArea.Owner?.Id, Is.EqualTo(Nora.Id));
            Assert.That(paymentsArea.StartedAt, Is.EqualTo(TargetNow));
            Assert.That(paymentsArea.TestState, Is.EqualTo(AreaTestState.IN_TEST));
            Assert.That(unfiled.Owner?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(unfiled.TestState, Is.EqualTo(AreaTestState.IN_TEST));
            Assert.That(audit.Select(row => row.ActorUserId), Is.EquivalentTo(new Guid?[] { Nora.Id, World.Member.Id }));
        });
    }

    [Test, Category("AC5"), Category("TP-016")]
    public async Task Should_RefuseNamingTheOwnerAndStartNothing_When_SomebodyElseOwnsThePart()
    {
        await RunStartCutAsync("Refund a card payment");
        await new AreaClient(Api, World.Manager.Token).SetAreaAsync(
            Release, AreaBodies.Area(Payments, 1, World.Member.Id, null), Cancellation);

        var refused = await NoraAssistantRuns.StartRawAsync(Release, RunStartBodies.Start(Payments, 1), Cancellation);
        var runs = await NoraRuns.ListAsync(Release, Payments, 1, Cancellation);
        var area = (await ContentsAsync(Release)).ReleaseAreas.Single(found => found.AreaId == Payments);
        var owners = await RunStartAsync(MemberRuns);

        AssertProblem(refused, HttpStatusCode.UnprocessableEntity, "area-owned");
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("Milo Member"));
            Assert.That(runs, Is.Empty);
            Assert.That(area.Owner?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(area.StartedAt, Is.Null);
            Assert.That(area.TestState, Is.EqualTo(AreaTestState.TO_DO));
            Assert.That(owners.StartedBy.Id, Is.EqualTo(World.Member.Id));
        });
    }

    [Test, Category("AC5"), Category("TP-017")]
    public async Task Should_AbandonOnlyThePartsRunningRun_When_ASecondRunStartsOnIt()
    {
        var keys = await RunStartCutAsync("Refund a card payment", "Payout list");
        await new AreaClient(Api, World.Manager.Token).MovePartAsync(Release, keys[1], 2, Cancellation);
        var test = await RunStartRunbookTestAsync("Refund above the limit");
        var first = await RunStartAsync(NoraAssistantRuns);
        var otherPart = await RunStartAsync(NoraAssistantRuns, 2);

        var second = await RunStartAsync(NoraAssistantRuns);
        var late = await NoraAssistantRuns.ResultRawAsync(
            Release, first.Id, test.Id, RunStartBodies.Passed("seen late"), Cancellation);

        var runs = await NoraRuns.ListAsync(Release, Payments, 1, Cancellation);
        var others = await NoraRuns.ListAsync(Release, Payments, 2, Cancellation);
        var abandoned = await NoraRuns.GetAsync(Release, first.Id, Cancellation);
        AssertProblem(late, HttpStatusCode.Conflict, "run-finished");
        Assert.Multiple(() =>
        {
            Assert.That(runs.Select(run => run.Id), Is.EqualTo(new[] { second.Id, first.Id }), "newest first");
            Assert.That(runs.Select(run => run.Number), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(
                runs.Select(run => run.Status),
                Is.EqualTo(new[] { RunbookRunStatus.RUNNING, RunbookRunStatus.ABANDONED }));
            Assert.That(others.Select(run => run.Id), Is.EqualTo(new[] { otherPart.Id }));
            Assert.That(others.Select(run => run.Status), Is.EqualTo(new[] { RunbookRunStatus.RUNNING }));
            Assert.That(abandoned.Results, Is.Empty);
        });
    }

    [Test, Category("AC5"), Category("TP-018")]
    public async Task Should_AnswerNotFoundAndStartNothing_When_TheReleaseHasNoSuchAreaOrPart()
    {
        await RunStartCutAsync("Refund a card payment");

        var noPart = await NoraRuns.StartRawAsync(Release, RunStartBodies.Start(Payments, 9), Cancellation);
        var emptyArea = await NoraRuns.StartRawAsync(Release, RunStartBodies.Start(Search, 1), Cancellation);
        var unknownArea = await NoraRuns.StartRawAsync(Release, RunStartBodies.Start(Ids.NewId(), 1), Cancellation);
        var listed = await NoraRuns.ListRawAsync(Release, Payments, 9, Cancellation);
        var runs = await NoraRuns.ListAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(noPart.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noPart.Content);
            Assert.That(emptyArea.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), emptyArea.Content);
            Assert.That(unknownArea.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), unknownArea.Content);
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), listed.Content);
            Assert.That(runs, Is.Empty);
        });
    }

    [Test, Category("AC6"), Category("TP-019")]
    public async Task Should_ReadWhoRanItOnWhatAndWhen_When_AnAssistantStartedTheRun()
    {
        await RunStartCutAsync("Refund a card payment");
        var started = await RunStartAsync(NoraAssistantRuns);

        var run = await MemberRuns.GetAsync(Release, started.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.StartedBy.Id, Is.EqualTo(Nora.Id));
            Assert.That(run.StartedBy.DisplayName, Is.EqualTo("Nora Tester"));
            Assert.That(run.Assistant, Is.EqualTo("Claude Code"));
            Assert.That(run.ReleaseId, Is.EqualTo(Release));
            Assert.That(run.AreaId, Is.EqualTo(Payments));
            Assert.That(run.Part, Is.EqualTo(1));
            Assert.That(run.Number, Is.EqualTo(1));
            Assert.That(run.Build, Is.EqualTo("2.4.0+318"));
            Assert.That(run.Environment, Is.EqualTo("staging"));
            Assert.That(run.StartedAt, Is.EqualTo(TargetNow));
            Assert.That(run.FinishedAt, Is.Null);
            Assert.That(run.Status, Is.EqualTo(RunbookRunStatus.RUNNING));
        });
    }

    [Test, Category("AC6"), Category("TP-020")]
    public async Task Should_ReadEachTestAsItWasRunWithOneResultPerTest_When_ResultsAreSavedAsTheRunGoes()
    {
        var key = (await RunStartCutAsync("Refund a card payment"))[0];
        var first = await RunStartRunbookTestAsync(
            "Refund above the limit",
            RunStartBodies.Test("Refund above the limit", "Refund 512.00 EUR.").With(
                "carries",
                new[] { RunStartBodies.Carry(key, RunStartBodies.SecondApproverId, RunStartBodies.SecondApprover) }));
        var second = await RunStartRunbookTestAsync(
            "Late refund",
            RunStartBodies.Test("Late refund", "Refund on day 31.").With(
                "carries", new[] { RunStartBodies.Carry(key, RunStartBodies.LateRefusalId, RunStartBodies.LateRefusal) }));
        var third = await RunStartRunbookTestAsync(
            "Receipt edge cases",
            RunStartBodies.Test("Receipt edge cases", "Declined card.")
                .With("carries", new[] { RunStartBodies.CarryIssue(key) }));
        var run = await RunStartAsync(NoraAssistantRuns);

        await NoraAssistantRuns.ResultAsync(
            Release, run.Id, first.Id, RunStartBodies.Passed("512.00 asked"), Cancellation);
        await NoraAssistantRuns.ResultAsync(
            Release, run.Id, second.Id, RunStartBodies.Failed("201", "API_ONLY"), Cancellation);
        await NoraAssistantRuns.ResultAsync(Release, run.Id, third.Id, RunStartBodies.NotRun("no card"), Cancellation);
        await NoraAssistantRuns.ResultAsync(
            Release, run.Id, second.Id, RunStartBodies.Passed("422", "API_ONLY"), Cancellation);

        var results = (await NoraRuns.GetAsync(Release, run.Id, Cancellation)).Results;
        Assert.Multiple(() =>
        {
            Assert.That(results.Select(result => result.TestId), Is.EqualTo(new[] { first.Id, second.Id, third.Id }));
            Assert.That(results.Select(result => result.Key), Is.EqualTo(new[] { "T1", "T2", "T3" }));
            Assert.That(
                results.Select(result => result.Title),
                Is.EqualTo(new[] { "Refund above the limit", "Late refund", "Receipt edge cases" }));
            Assert.That(
                results.Select(result => result.RevisionId),
                Is.EqualTo(new[] { first.RevisionId, second.RevisionId, third.RevisionId }));
            Assert.That(
                results.Select(result => result.Outcome),
                Is.EqualTo(new[] { RunResultOutcome.PASSED, RunResultOutcome.PASSED, RunResultOutcome.NOT_RUN }));
            Assert.That(
                results.Select(result => result.Checked),
                Is.EqualTo(new RunSurface?[] { RunSurface.SCREEN, RunSurface.API_ONLY, null }));
            Assert.That(results.Select(result => result.Observed), Is.EqualTo(new[] { "512.00 asked", "422", "no card" }));
            Assert.That(results.Select(result => result.RecordedAt), Is.All.EqualTo(TargetNow));
            Assert.That(
                results.SelectMany(result => result.Carries).Select(carry => (carry.IssueKey, carry.CheckId, carry.CheckText)),
                Is.EqualTo(new (string, string?, string?)[]
                {
                    (key, RunStartBodies.SecondApproverId, RunStartBodies.SecondApprover),
                    (key, RunStartBodies.LateRefusalId, RunStartBodies.LateRefusal),
                    (key, null, null),
                }));
        });
    }

    [Test, Category("AC6"), Category("TP-021")]
    public async Task Should_RefuseAndSaveNothing_When_AResultLacksWhatWasLookedAtOrTheTestIsNotThisRuns()
    {
        await RunStartCutAsync("Refund a card payment");
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var valid = await RunStartRunbookTestAsync("Refund above the limit");
        var frontendOnly = await RunStartRunbookTestAsync(
            "Download button",
            RunStartBodies.Test("Download button", "Press it.").With("stackId", frontend.Stack));
        var backendOnly = await RunStartRunbookTestAsync(
            "Nightly job",
            RunStartBodies.Test("Nightly job", "Run it.").With("stackId", Backend.Stack));
        var draftTest = await RunStartRunbookTestAsync("Old flow");
        var retired = await ManagerRuns.UpdateTestAsync(
            draftTest.Id,
            RunStartBodies.Test("Old flow", "Old flow.").With("retired", true).With("replaces", draftTest.RevisionId),
            Cancellation);
        var otherArea = await RunStartRunbookTestAsync("Checkout total", areaId: Checkout);
        var run = await RunStartAsync(NoraAssistantRuns);
        var body = RunStartBodies.Passed("seen");

        var fields = await RunStartSweep.FieldAnswersAsync(NoraAssistantRuns, Release, run.Id, valid.Id, Cancellation);
        var wrongArea = await NoraAssistantRuns.ResultRawAsync(Release, run.Id, otherArea.Id, body, Cancellation);
        var wrongStack = await NoraAssistantRuns.ResultRawAsync(Release, run.Id, frontendOnly.Id, body, Cancellation);
        var gone = await NoraAssistantRuns.ResultRawAsync(Release, run.Id, retired.Id, body, Cancellation);
        await NoraAssistantRuns.ResultAsync(Release, run.Id, backendOnly.Id, body, Cancellation);

        var read = await NoraRuns.GetAsync(Release, run.Id, Cancellation);
        AssertProblem(wrongArea, HttpStatusCode.UnprocessableEntity, "not-a-runbook-test");
        AssertProblem(wrongStack, HttpStatusCode.UnprocessableEntity, "not-a-runbook-test");
        AssertProblem(gone, HttpStatusCode.UnprocessableEntity, "not-a-runbook-test");
        Assert.Multiple(() =>
        {
            Assert.That(fields, Is.EqualTo(RunStartFieldAnswers.Every(HttpStatusCode.BadRequest)));
            Assert.That(read.Results.Select(result => result.TestId), Is.EqualTo(new[] { backendOnly.Id }));
        });
    }

    [Test, Category("AC7"), Category("TP-022")]
    public async Task Should_ClaimOnlyTheCallersDraftsAndServeThem_When_AResultNamesThem()
    {
        await RunStartCutAsync("Refund a card payment");
        var test = await RunStartRunbookTestAsync("Refund above the limit");
        var run = await RunStartAsync(NoraAssistantRuns);
        var first = await VerdictDraftAsync(NoraAssistant, "refund.png", "image/png");
        var second = await VerdictDraftAsync(NoraAssistant, "refund.log", "text/plain");

        await NoraAssistantRuns.ResultAsync(
            Release, run.Id, test.Id, RunStartBodies.Passed("asked").With("draftIds", new[] { first }), Cancellation);
        var saved = await NoraAssistantRuns.ResultAsync(
            Release, run.Id, test.Id, RunStartBodies.Passed("asked").With("draftIds", new[] { second }), Cancellation);
        var whole = await NoraRuns.FileRawAsync(Release, run.Id, first, null, Cancellation);
        var part = await NoraRuns.FileRawAsync(Release, run.Id, first, "bytes=0-4", Cancellation);
        var fresh = await VerdictDraftAsync(NoraAssistant, "fresh.png", "image/png");
        var miloDraft = await VerdictDraftAsync(World.Member, "milo.png", "image/png");
        var elsewhere = await VerdictDraftAsync(Nora, "elsewhere.png", "image/png", World.OtherProject);
        var somebodyElses = await NoraAssistantRuns.ResultRawAsync(
            Release, run.Id, test.Id, RunStartBodies.Passed("asked").With("draftIds", new[] { fresh, miloDraft }), Cancellation);
        var anotherProjects = await NoraAssistantRuns.ResultRawAsync(
            Release, run.Id, test.Id, RunStartBodies.Passed("asked").With("draftIds", new[] { fresh, elsewhere }), Cancellation);
        var unchanged = (await NoraRuns.GetAsync(Release, run.Id, Cancellation)).Results.Single();
        var later = await NoraAssistantRuns.ResultAsync(
            Release, run.Id, test.Id, RunStartBodies.Passed("asked").With("draftIds", new[] { fresh }), Cancellation);

        var claimed = await Media.AttachmentAsync(World.Company, first, Cancellation);
        AssertProblem(somebodyElses, HttpStatusCode.Conflict, "not-your-draft");
        AssertProblem(anotherProjects, HttpStatusCode.Conflict, "not-your-draft");
        Assert.Multiple(() =>
        {
            Assert.That(saved.Attachments.Select(file => file.Id), Is.EquivalentTo(new[] { first, second }));
            Assert.That(
                saved.Attachments.Single(file => file.Id == first).Url,
                Does.EndWith(RunStartClient.FilePath(Release, run.Id, first)));
            Assert.That(whole.StatusCode, Is.EqualTo(HttpStatusCode.OK), whole.Content);
            Assert.That(whole.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("hello world")));
            Assert.That(part.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent), part.Content);
            Assert.That(part.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("hello")));
            Assert.That(ApiClient.Header(part, "Content-Range"), Is.EqualTo("bytes 0-4/11"));
            Assert.That(claimed?.OwnerType, Is.EqualTo("RUN_RESULT"), "no longer a draft, so the sweep leaves it");
            Assert.That(unchanged.Attachments.Select(file => file.Id), Is.EquivalentTo(new[] { first, second }));
            Assert.That(later.Attachments.Select(file => file.Id), Is.EquivalentTo(new[] { first, second, fresh }));
        });
    }

    [Test, Category("AC7"), Category("TP-023")]
    public async Task Should_TakeAFileOfAHundredMegabytesThroughAProjectLink_When_TheTestCarriesNoIssue()
    {
        await RunStartCutAsync("Refund a card payment");
        var test = await RunStartRunbookTestAsync("Environment smoke");
        var run = await RunStartAsync(NoraAssistantRuns);
        using var tooBig = new GeneratedFileStream(GeneratedFileStream.LargestAllowed + 1);
        using var largest = new GeneratedFileStream(GeneratedFileStream.LargestAllowed);

        var link = await NoraAssistantRuns.ProjectLinkAsync(World.Project, Cancellation);
        var over = await Api.UploadLinks.SendRawAsync(link.Url, "recording.mp4", "video/mp4", tooBig, Cancellation);
        var taken = await Api.UploadLinks.SendRawAsync(link.Url, "recording.mp4", "video/mp4", largest, Cancellation);
        var again = await Api.UploadLinks.SendRawAsync(link.Url, "second.mp4", "video/mp4", [1], Cancellation);
        Assert.That(taken.StatusCode, Is.EqualTo(HttpStatusCode.Created), taken.Content);
        var draft = ApiClient.Deserialize<Attachment>(taken);
        var saved = await NoraAssistantRuns.ResultAsync(
            Release, run.Id, test.Id, RunStartBodies.Passed("played").With("draftIds", new[] { draft.Id }), Cancellation);
        var unused = await NoraAssistantRuns.ProjectLinkAsync(World.Project, Cancellation);
        await Seed.RevokeProjectGrantsAsync(World.Company, Nora.Id, World.Project, Cancellation);
        var lost = await Api.UploadLinks.SendRawAsync(unused.Url, "late.log", "text/plain", [1], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(link.ExpiresAt, Is.EqualTo(TargetNow.AddMinutes(15)));
            Assert.That(over.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge), over.Content);
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.Gone), "a link takes one file: " + again.Content);
            Assert.That(saved.Attachments.Select(file => (file.Id, file.SizeBytes)), Is.EqualTo(new[] { (draft.Id, 104_857_600L) }));
            Assert.That(lost.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), lost.Content);
        });
    }

    [Test, Category("AC7"), Category("AC18"), Category("TP-024")]
    public async Task Should_LetTheUploaderOrAManagerRemoveAFileUntilTheReleaseIsClosed_When_ARunHoldsFiles()
    {
        var key = (await RunStartCutAsync("Refund a card payment"))[0];
        var test = await RunStartRunbookTestAsync("Refund above the limit");
        var run = await RunStartAsync(NoraAssistantRuns);
        var own = await VerdictDraftAsync(NoraAssistant, "own.png", "image/png");
        var managed = await VerdictDraftAsync(NoraAssistant, "managed.png", "image/png");
        var kept = await VerdictDraftAsync(NoraAssistant, "kept.png", "image/png");
        await NoraAssistantRuns.ResultAsync(
            Release,
            run.Id,
            test.Id,
            RunStartBodies.Passed("asked").With("draftIds", new[] { own, managed, kept }),
            Cancellation);

        var another = await MemberRuns.RemoveFileRawAsync(Release, run.Id, own, Cancellation);
        var stillThere = await NoraRuns.FileRawAsync(Release, run.Id, own, null, Cancellation);
        var uploader = await NoraRuns.RemoveFileRawAsync(Release, run.Id, own, Cancellation);
        var manager = await ManagerRuns.RemoveFileRawAsync(Release, run.Id, managed, Cancellation);
        var removed = await NoraRuns.FileRawAsync(Release, run.Id, own, null, Cancellation);
        var listed = (await NoraRuns.GetAsync(Release, run.Id, Cancellation)).Results.Single();
        await RunStartCloseAsync(key);
        var closedByUploader = await NoraRuns.RemoveFileRawAsync(Release, run.Id, kept, Cancellation);
        var closedByManager = await ManagerRuns.RemoveFileRawAsync(Release, run.Id, kept, Cancellation);
        var served = await NoraRuns.FileRawAsync(Release, run.Id, kept, null, Cancellation);

        AssertProblem(closedByUploader, HttpStatusCode.UnprocessableEntity, "release-frozen");
        AssertProblem(closedByManager, HttpStatusCode.UnprocessableEntity, "release-frozen");
        Assert.Multiple(() =>
        {
            Assert.That(another.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), another.Content);
            Assert.That(stillThere.StatusCode, Is.EqualTo(HttpStatusCode.OK), stillThere.Content);
            Assert.That(uploader.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), uploader.Content);
            Assert.That(manager.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), manager.Content);
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), removed.Content);
            Assert.That(listed.Attachments.Select(file => file.Id), Is.EqualTo(new[] { kept }));
            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        });
    }

    [Test, Category("AC18"), Category("TP-030")]
    public async Task Should_StartNoRun_When_TheReleaseIsOpenOrClosed()
    {
        var key = (await RunStartCutAsync("Refund a card payment"))[0];
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var button = await TaskInAsync(frontend, "Receipt download button", Payments);
        await DoneAsync(button);
        await RunStartCloseAsync(key);

        var open = await NoraRuns.StartRawAsync(frontend.Release, RunStartBodies.Start(Payments, 1), Cancellation);
        var closed = await NoraRuns.StartRawAsync(Release, RunStartBodies.Start(Payments, 1), Cancellation);
        await CutAsync(frontend.Release);

        var onceOpen = await NoraRuns.ListAsync(frontend.Release, Payments, 1, Cancellation);
        var onClosed = await NoraRuns.ListAsync(Release, Payments, 1, Cancellation);
        AssertProblem(open, HttpStatusCode.UnprocessableEntity, "release-not-cut");
        AssertProblem(closed, HttpStatusCode.UnprocessableEntity, "release-frozen");
        Assert.Multiple(() =>
        {
            Assert.That(onceOpen, Is.Empty);
            Assert.That(onClosed, Is.Empty);
        });
    }

    [Test, Category("AC18"), Category("TP-031")]
    public async Task Should_AbandonTheRunningRunAndRefuseItsNextResultAsFrozen_When_TheReleaseCloses()
    {
        var key = (await RunStartCutAsync("Refund a card payment"))[0];
        var test = await RunStartRunbookTestAsync("Refund above the limit");
        var run = await RunStartAsync(NoraAssistantRuns);
        var draft = await VerdictDraftAsync(NoraAssistant, "refund.png", "image/png");
        await NoraAssistantRuns.ResultAsync(
            Release, run.Id, test.Id, RunStartBodies.Passed("asked").With("draftIds", new[] { draft }), Cancellation);
        await RunStartCloseAsync(key);

        var late = await NoraAssistantRuns.ResultRawAsync(Release, run.Id, test.Id, RunStartBodies.Failed("late"), Cancellation);

        var read = await NoraRuns.GetAsync(Release, run.Id, Cancellation);
        var listed = await NoraRuns.ListAsync(Release, Payments, 1, Cancellation);
        var file = await NoraRuns.FileRawAsync(Release, run.Id, draft, null, Cancellation);
        AssertProblem(late, HttpStatusCode.UnprocessableEntity, "release-frozen");
        Assert.Multiple(() =>
        {
            Assert.That(read.Status, Is.EqualTo(RunbookRunStatus.ABANDONED));
            Assert.That(read.FinishedAt, Is.Null);
            Assert.That(read.Results.Select(result => result.Observed), Is.EqualTo(new[] { "asked" }));
            Assert.That(listed.Select(summary => summary.Status), Is.EqualTo(new[] { RunbookRunStatus.ABANDONED }));
            Assert.That(file.StatusCode, Is.EqualTo(HttpStatusCode.OK), file.Content);
        });
    }

    [Test, Category("AC4"), Category("TP-033")]
    public async Task Should_MarkWhatIsNewOrChangedSinceTheCallersRun_When_TheyHaveRunTheArea()
    {
        await RunStartCutAsync("Refund a card payment");
        var test = await RunStartRunbookTestAsync("Refund above the limit");
        var neverRun = (await NoraAssistantRuns.RunbookAsync(World.Project, Payments, Cancellation)).Tests.Single();
        var neverRunBook = (await NoraAssistantRuns.RunbooksAsync(World.Project, Cancellation)).Single();
        var run = await RunStartAsync(NoraAssistantRuns);
        await NoraAssistantRuns.ResultAsync(Release, run.Id, test.Id, RunStartBodies.Passed("asked"), Cancellation);
        await SqlAsync("UPDATE runbook_revision SET created_at = created_at - interval '2 minutes'");
        await SqlAsync("UPDATE runbook_run SET started_at = started_at - interval '1 minute'");
        await SqlAsync("UPDATE runbook_run_result SET recorded_at = recorded_at - interval '1 minute'");

        var afterRun = (await NoraAssistantRuns.RunbookAsync(World.Project, Payments, Cancellation)).Tests.Single();
        var runBook = (await NoraAssistantRuns.RunbooksAsync(World.Project, Cancellation)).Single();
        await ManagerRuns.UpdateTestAsync(
            test.Id,
            RunStartBodies.Test("Refund above the limit", "Refund 500.01 EUR.").With("replaces", test.RevisionId),
            Cancellation);
        await RunStartRunbookTestAsync("Late refund");
        var edited = (await NoraAssistantRuns.RunbookAsync(World.Project, Payments, Cancellation)).Tests;
        var others = (await MemberRuns.RunbookAsync(World.Project, Payments, Cancellation)).Tests;

        Assert.Multiple(() =>
        {
            Assert.That(neverRun.ChangedSinceYourRun, Is.True);
            Assert.That(neverRun.LastResult, Is.Null);
            Assert.That(neverRunBook.LastRunAt, Is.Null);
            Assert.That(afterRun.ChangedSinceYourRun, Is.False);
            Assert.That(afterRun.LastResult, Is.EqualTo(RunResultOutcome.PASSED));
            Assert.That(runBook.LastRunAt, Is.EqualTo(TargetNow.AddMinutes(-1)));
            Assert.That(edited.Select(found => found.ChangedSinceYourRun), Is.EqualTo(new[] { true, true }));
            Assert.That(
                edited.Select(found => found.LastResult),
                Is.EqualTo(new RunResultOutcome?[] { RunResultOutcome.PASSED, null }));
            Assert.That(others.Select(found => found.ChangedSinceYourRun), Is.EqualTo(new[] { true, true }));
        });
    }
}
