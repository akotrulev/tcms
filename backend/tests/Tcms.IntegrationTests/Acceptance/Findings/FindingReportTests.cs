using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// Recording a finding, completing it, its files, its list, its owner and notes (spec <c>docs/specs/2026-12-20-findings-design.md</c>,
/// AC1–AC5, AC9, AC12, AC13; scenarios TP-007–023 of <c>docs/test-plans/046-findings.md</c>). <c>Nora</c> is the tester, <c>Mara</c> the
/// Manager and <c>Milo</c> another Member.
/// </summary>
public sealed class FindingReportTests : RunStartTest
{
    private const string Ruled = "A refund of 0.00 EUR is refused.";

    private const string Ruling = "Ruling by Milo, 2026-12-23";

    private RecFindingClient NoraFindings => RecAs(Nora);

    private RecFindingClient MemberFindings => RecAs(World.Member);

    [Test, Category("AC1"), Category("TP-007")]
    public async Task Should_NumberAndAttributeEachFinding_When_MembersRecordAgainstARun()
    {
        var (key, run) = await RecCutAndRunAsync();
        var elsewhere = await RecRunElsewhereAsync();
        var outside = await FileAsync("Task", "Not in this release", Payments);
        var report = RecBodies.Bug().With("foundInKey", key);

        var both = await Task.WhenAll(
            NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, report), Cancellation),
            MemberFindings.CreateAsync(Release, RecBodies.Record(run.Id, report), Cancellation));
        var notOfTheRelease = await NoraFindings.CreateRawAsync(
            Release, RecBodies.Record(run.Id, report.Copy().With("foundInKey", outside)), Cancellation);
        var runOfAnother = await NoraFindings.CreateRawAsync(Release, RecBodies.Record(elsewhere.Id, report), Cancellation);

        var byNora = await NoraFindings.GetAsync(Release, both[0].Id, Cancellation);
        var byMilo = await NoraFindings.GetAsync(Release, both[1].Id, Cancellation);
        var listed = await NoraFindings.ListAsync(World.Project, [("releaseId", Release.ToString("D"))], Cancellation);
        var audit = await Access.AuditRowsAsync(World.Company, "release.finding_recorded", Cancellation);
        AssertProblem(notOfTheRelease, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
        Assert.Multiple(() =>
        {
            Assert.That(runOfAnother.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), runOfAnother.Content);
            Assert.That(both.Select(finding => finding.Number).Order(), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(byNora.CreatedBy.Id, Is.EqualTo(Nora.Id), "recorder");
            Assert.That(byNora.Owner?.Id, Is.EqualTo(Nora.Id), "owner");
            Assert.That(byMilo.CreatedBy.Id, Is.EqualTo(World.Member.Id), "recorder");
            Assert.That(byMilo.Owner?.Id, Is.EqualTo(World.Member.Id), "owner");
            Assert.That(byNora.ByAssistant, Is.False);
            Assert.That(byMilo.ByAssistant, Is.False);
            Assert.That(byNora.Status, Is.EqualTo(FindingStatus.OPEN));
            Assert.That(byNora.FoundInKey, Is.EqualTo(key));
            Assert.That(byNora.RunId, Is.EqualTo(run.Id));
            Assert.That(byNora.RunNumber, Is.EqualTo(1));
            Assert.That(byNora.StackName, Is.EqualTo("Backend"));
            Assert.That(byNora.Version, Is.EqualTo("2.4.0"));
            Assert.That(byNora.Title, Is.EqualTo(RecBodies.Title));
            Assert.That(listed.Items.Select(finding => finding.Number), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(listed.Total, Is.EqualTo(2));
            Assert.That(audit, Has.Count.EqualTo(2));
        });
    }

    [Test, Category("AC1"), Category("TP-008")]
    public async Task Should_FlagTheFindingAndNameThePerson_When_TheirAssistantRecordsOnTheirRun()
    {
        var (_, run) = await RecCutAndRunAsync();

        var recorded = await RecAs(NoraAssistant).CreateAsync(Release, RecBodies.Record(run.Id, RecBodies.Bug()), Cancellation);

        var read = await NoraFindings.GetAsync(Release, recorded.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(read.ByAssistant, Is.True);
            Assert.That(read.CreatedBy.Id, Is.EqualTo(Nora.Id), "recorder");
            Assert.That(read.Owner?.Id, Is.EqualTo(Nora.Id), "owner");
            Assert.That(read.Number, Is.EqualTo(1));
        });
    }

    [Test, Category("AC1"), Category("TP-009")]
    public async Task Should_AnswerTheSameFindingAndSpendNoNumber_When_AnIdempotencyKeyIsReplayed()
    {
        var (_, run) = await RecCutAndRunAsync();
        var body = RecBodies.Record(run.Id, RecBodies.Bug());

        var first = await NoraFindings.CreateRawAsync(Release, body, Cancellation, "k-46");
        var replay = await NoraFindings.CreateRawAsync(Release, body, Cancellation, "k-46");
        var listed = await NoraFindings.ListAsync(World.Project, [("releaseId", Release.ToString("D"))], Cancellation);
        var next = await NoraFindings.CreateAsync(Release, body, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(replay.StatusCode, Is.EqualTo(HttpStatusCode.OK), replay.Content);
        });
        var created = ApiClient.Deserialize<Finding>(first);
        var replayed = ApiClient.Deserialize<Finding>(replay);
        Assert.Multiple(() =>
        {
            Assert.That(replayed.Id, Is.EqualTo(created.Id));
            Assert.That(listed.Items.Select(finding => finding.Id), Is.EqualTo(new[] { created.Id }));
            Assert.That(next.Number, Is.EqualTo(2));
        });
    }

    [Test, Category("AC2"), Category("TP-010")]
    public async Task Should_NameEachEmptyPartAndStillSave_When_TheReportLacksIt()
    {
        var (_, run) = await RecCutAndRunAsync();
        Task<Finding> Record(CaseBody report) => NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, report), Cancellation);

        var bare = await Record(new CaseBody().With("title", "Only a title").With("kind", "BUG"));
        var blankSteps = await Record(RecBodies.Bug().With("steps", "   "));
        var emptyActual = await Record(RecBodies.Bug().With("actual", string.Empty));
        var blankAccount = await Record(RecBodies.Bug().With("account", "\n\t"));
        var whole = await Record(RecBodies.Bug());
        var noEnvironment = await NoraFindings.UpdateAsync(
            Release, whole.Id, RecBodies.Update(RecBodies.Bug(), whole.RowVersion).Without("environment"), Cancellation);
        var noBuild = await NoraFindings.UpdateAsync(
            Release, whole.Id, RecBodies.Update(RecBodies.Bug(), noEnvironment.RowVersion).Without("build"), Cancellation);
        var noFive = await NoraFindings.UpdateAsync(
            Release,
            whole.Id,
            RecBodies.Update(RecBodies.Bug(), noBuild.RowVersion)
                .Without("steps")
                .Without("actual")
                .Without("environment")
                .Without("build")
                .Without("account"),
            Cancellation);

        var read = await NoraFindings.GetAsync(Release, bare.Id, Cancellation);
        var everythingBare = new[]
        {
            FindingMissing.STEPS, FindingMissing.ACTUAL, FindingMissing.ACCOUNT, FindingMissing.EVIDENCE,
            FindingMissing.EXPECTED, FindingMissing.DECIDED_BY,
        };
        Assert.Multiple(() =>
        {
            Assert.That(bare.Missing, Is.EqualTo(everythingBare), "title and kind only");
            Assert.That(read.Missing, Is.EqualTo(everythingBare), "read back");
            Assert.That(blankSteps.Missing, Is.EqualTo(new[] { FindingMissing.STEPS }), "steps of spaces");
            Assert.That(emptyActual.Missing, Is.EqualTo(new[] { FindingMissing.ACTUAL }), "empty actual");
            Assert.That(blankAccount.Missing, Is.EqualTo(new[] { FindingMissing.ACCOUNT }), "account of whitespace");
            Assert.That(whole.Missing, Is.Empty, "every part present");
            Assert.That(noEnvironment.Missing, Is.EqualTo(new[] { FindingMissing.ENVIRONMENT }), "environment left out");
            Assert.That(noBuild.Missing, Is.EqualTo(new[] { FindingMissing.BUILD }), "build left out");
            Assert.That(
                noFive.Missing,
                Is.EqualTo(new[]
                {
                    FindingMissing.STEPS, FindingMissing.ACTUAL, FindingMissing.ENVIRONMENT, FindingMissing.BUILD,
                    FindingMissing.ACCOUNT,
                }),
                "five left out");
        });
    }

    [Test, Category("AC2"), Category("TP-011")]
    public async Task Should_NameEvidenceMissing_When_ThereIsNoFileAndNoReason()
    {
        var (_, run) = await RecCutAndRunAsync();
        var filmed = await RunStartRunbookTestAsync("Refund above the limit");
        var unfilmed = await RunStartRunbookTestAsync("Refund a late payment");
        var shot = await RecDraftAsync(Nora, "refund-total.png", "image/png", "result shot");
        await NoraRuns.ResultAsync(
            Release, run.Id, filmed.Id, RunStartBodies.Failed("sent at once").With("draftIds", new[] { shot }), Cancellation);
        await NoraRuns.ResultAsync(Release, run.Id, unfilmed.Id, RunStartBodies.Failed("sent late"), Cancellation);
        var own = await RecDraftAsync(Nora, "api.log", "text/plain", "own log");
        var noReason = RecBodies.Bug().Without("noFileReason");
        Task<Finding> Record(CaseBody report) => NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, report), Cancellation);

        var nothing = await Record(noReason);
        var blankReason = await Record(noReason.Copy().With("noFileReason", "  "));
        var citedWithoutFile = await Record(noReason.Copy().With("testId", unfilmed.Id));
        var ownFile = await Record(noReason.Copy().With("draftIds", new[] { own }));
        var citedFile = await Record(noReason.Copy().With("testId", filmed.Id));
        var reason = await Record(RecBodies.Bug());

        var evidence = new[] { FindingMissing.EVIDENCE };
        Assert.Multiple(() =>
        {
            Assert.That(nothing.Missing, Is.EqualTo(evidence), "no file, no reason");
            Assert.That(blankReason.Missing, Is.EqualTo(evidence), "a reason of spaces");
            Assert.That(citedWithoutFile.Missing, Is.EqualTo(evidence), "the cited result has no file");
            Assert.That(ownFile.Missing, Is.Empty, "a file of its own");
            Assert.That(citedFile.Missing, Is.Empty, "the cited result's file");
            Assert.That(reason.Missing, Is.Empty, "a reason");
        });
    }

    [Test, Category("AC2"), Category("TP-012")]
    public async Task Should_AskForExpectedAndDecidedByOfABugOnly_When_TheyAreAbsent()
    {
        var (_, run) = await RecCutAndRunAsync();
        Task<Finding> Record(CaseBody report) => NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, report), Cancellation);

        var noExpected = await Record(RecBodies.Bug().Without("expected"));
        var noDecidedBy = await Record(RecBodies.Bug().Without("decidedBy"));
        var neither = await Record(RecBodies.Bug().Without("expected").Without("decidedBy"));
        var question = await Record(RecBodies.Question());

        Assert.Multiple(() =>
        {
            Assert.That(noExpected.Missing, Is.EqualTo(new[] { FindingMissing.EXPECTED }));
            Assert.That(noDecidedBy.Missing, Is.EqualTo(new[] { FindingMissing.DECIDED_BY }));
            Assert.That(neither.Missing, Is.EqualTo(new[] { FindingMissing.EXPECTED, FindingMissing.DECIDED_BY }));
            Assert.That(question.Missing, Is.Empty, "a question");
        });
    }

    [Test, Category("AC2"), Category("TP-013")]
    public async Task Should_TakeEnvironmentAndBuildFromTheRun_When_TheyAreLeftOut()
    {
        var (_, run) = await RecCutAndRunAsync();
        Task<Finding> Record(CaseBody report) => NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, report), Cancellation);

        var absent = await Record(RecBodies.Bug());
        var sent = await Record(RecBodies.Bug().With("environment", "prod-like").With("build", "2.4.0+999"));
        var blank = await Record(RecBodies.Bug().With("environment", "  ").With("build", "  "));

        Assert.Multiple(() =>
        {
            Assert.That(absent.Environment, Is.EqualTo("stage"), "left out");
            Assert.That(absent.Build, Is.EqualTo("2.4.0+318"), "left out");
            Assert.That(sent.Environment, Is.EqualTo("prod-like"), "sent");
            Assert.That(sent.Build, Is.EqualTo("2.4.0+999"), "sent");
            Assert.That(blank.Environment, Is.EqualTo("stage"), "blank");
            Assert.That(blank.Build, Is.EqualTo("2.4.0+318"), "blank");
        });
    }

    [Test, Category("AC3"), Category("TP-014")]
    public async Task Should_MakeTheCallersDraftsTheFindingsFiles_When_TheyAreSentOrReferenced()
    {
        var (_, run) = await RecCutAndRunAsync();
        var sent = await RecDraftAsync(Nora, "sent.log", "text/plain", "sent by id");
        var inSteps = await RecDraftAsync(Nora, "steps.png", "image/png", "shown in the steps");
        var inActual = await RecDraftAsync(Nora, "actual.png", "image/png", "shown in what happened");
        var link = await NoraRuns.ProjectLinkAsync(World.Project, Cancellation);
        var linked = await Api.UploadLinks.SendAsync(
            link.Url, "linked.log", "text/plain", Encoding.UTF8.GetBytes("sent through a link"), Cancellation);
        var spare = await RecDraftAsync(Nora, "spare.log", "text/plain", "mine");
        var anothers = await RecDraftAsync(World.Member, "milo.log", "text/plain", "not mine");

        var refused = await NoraFindings.CreateRawAsync(
            Release,
            RecBodies.Record(run.Id, RecBodies.Bug().With("draftIds", new[] { spare, anothers })),
            Cancellation);
        var afterRefusal = await NoraFindings.ListAsync(World.Project, [("releaseId", Release.ToString("D"))], Cancellation);
        var claimedByRefusal = await new MediaProbe(Suite.OwnerConnectionString).AttachmentsAsync(World.Company, Cancellation);
        var finding = await NoraFindings.CreateAsync(
            Release,
            RecBodies.Record(
                run.Id,
                RecBodies.Bug()
                    .With("steps", $"1. Refund 512.00 EUR. ![steps](attachment:{inSteps})")
                    .With("actual", $"No approver is asked. ![actual](attachment:{inActual})")
                    .With("draftIds", new[] { sent, linked.Id })),
            Cancellation);
        var whole = await NoraFindings.FileRawAsync(Release, finding.Id, sent, null, Cancellation);
        var part = await NoraFindings.FileRawAsync(Release, finding.Id, sent, "bytes=0-3", Cancellation);
        var referencedInSteps = await NoraFindings.FileRawAsync(Release, finding.Id, inSteps, null, Cancellation);
        var referencedInActual = await NoraFindings.FileRawAsync(Release, finding.Id, inActual, null, Cancellation);
        var throughTheLink = await NoraFindings.FileRawAsync(Release, finding.Id, linked.Id, null, Cancellation);

        AssertProblem(refused, HttpStatusCode.Conflict, "not-your-draft");
        Assert.Multiple(() =>
        {
            Assert.That(afterRefusal.Items, Is.Empty, "no finding was recorded");
            Assert.That(claimedByRefusal.Select(row => row.OwnerType), Has.None.EqualTo("FINDING"), "nothing was claimed");
            Assert.That(
                finding.Attachments.Select(file => file.Filename).Order(StringComparer.Ordinal),
                Is.EqualTo(new[] { "actual.png", "linked.log", "sent.log", "steps.png" }));
            Assert.That(
                finding.Attachments.Single(file => file.Id == sent).Url,
                Is.EqualTo(RecFindingClient.FilePath(Release, finding.Id, sent)));
            Assert.That(whole.StatusCode, Is.EqualTo(HttpStatusCode.OK), whole.Content);
            Assert.That(whole.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("sent by id")));
            Assert.That(part.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent), part.Content);
            Assert.That(part.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("sent")));
            Assert.That(referencedInSteps.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("shown in the steps")));
            Assert.That(referencedInActual.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("shown in what happened")));
            Assert.That(throughTheLink.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("sent through a link")));
        });
    }

    [Test, Category("AC3"), Category("TP-015")]
    public async Task Should_ShowTheCitedResultsFilesWithItsOwn_When_AFindingCitesATest()
    {
        var (_, run) = await RecCutAndRunAsync();
        var failed = await RunStartRunbookTestAsync("Refund above the limit");
        var unrun = await RunStartRunbookTestAsync("Refund a late payment");
        var shot = await RecDraftAsync(Nora, "refund-total.png", "image/png", "result shot");
        await NoraRuns.ResultAsync(
            Release, run.Id, failed.Id, RunStartBodies.Failed("sent at once").With("draftIds", new[] { shot }), Cancellation);
        await RecAgeFileAsync(shot);
        var log = await RecDraftAsync(Nora, "api.log", "text/plain", "own log");

        var finding = await NoraFindings.CreateAsync(
            Release,
            RecBodies.Record(run.Id, RecBodies.Bug().With("testId", failed.Id).With("draftIds", new[] { log })),
            Cancellation);
        var cited = await NoraFindings.FileRawAsync(Release, finding.Id, shot, null, Cancellation);
        var own = await NoraFindings.FileRawAsync(Release, finding.Id, log, null, Cancellation);
        var withoutResult = await NoraFindings.CreateRawAsync(
            Release, RecBodies.Record(run.Id, RecBodies.Bug().With("testId", unrun.Id)), Cancellation);
        var listed = await NoraFindings.ListAsync(World.Project, [("releaseId", Release.ToString("D"))], Cancellation);

        AssertProblem(withoutResult, HttpStatusCode.UnprocessableEntity, "not-a-run-result");
        Assert.Multiple(() =>
        {
            Assert.That(finding.TestId, Is.EqualTo(failed.Id));
            Assert.That(finding.TestKey, Is.EqualTo(failed.Key));
            Assert.That(
                finding.Attachments.Select(file => file.Filename), Is.EqualTo(new[] { "refund-total.png", "api.log" }));
            Assert.That(
                finding.Attachments.Select(file => file.Url),
                Is.EqualTo(new[]
                {
                    RecFindingClient.FilePath(Release, finding.Id, shot), RecFindingClient.FilePath(Release, finding.Id, log),
                }));
            Assert.That(cited.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("result shot")), cited.Content);
            Assert.That(own.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("own log")), own.Content);
            Assert.That(listed.Total, Is.EqualTo(1), "the refused record left nothing");
        });
    }

    [Test, Category("AC3"), Category("TP-016")]
    public async Task Should_RemoveOnlyTheFindingsOwnFile_When_ItsUploaderOrAManagerAsks()
    {
        var (_, run) = await RecCutAndRunAsync();
        var failed = await RunStartRunbookTestAsync("Refund above the limit");
        var shot = await RecDraftAsync(Nora, "refund-total.png", "image/png", "result shot");
        await NoraRuns.ResultAsync(
            Release, run.Id, failed.Id, RunStartBodies.Failed("sent at once").With("draftIds", new[] { shot }), Cancellation);
        var first = await RecDraftAsync(Nora, "api.log", "text/plain", "first log");
        var second = await RecDraftAsync(Nora, "second.log", "text/plain", "second log");
        var finding = await NoraFindings.CreateAsync(
            Release,
            RecBodies.Record(run.Id, RecBodies.Bug().With("testId", failed.Id).With("draftIds", new[] { first, second })),
            Cancellation);

        var byAnother = await MemberFindings.RemoveFileRawAsync(Release, finding.Id, first, Cancellation);
        var byUploader = await NoraFindings.RemoveFileRawAsync(Release, finding.Id, first, Cancellation);
        var byManager = await RecAs(World.Manager).RemoveFileRawAsync(Release, finding.Id, second, Cancellation);
        var cited = await NoraFindings.RemoveFileRawAsync(Release, finding.Id, shot, Cancellation);
        var citedServed = await NoraFindings.FileRawAsync(Release, finding.Id, shot, null, Cancellation);
        var removedServed = await NoraFindings.FileRawAsync(Release, finding.Id, first, null, Cancellation);

        var read = await NoraFindings.GetAsync(Release, finding.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(byAnother.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byAnother.Content);
            Assert.That(byUploader.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), byUploader.Content);
            Assert.That(byManager.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), byManager.Content);
            Assert.That(cited.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), cited.Content);
            Assert.That(citedServed.StatusCode, Is.EqualTo(HttpStatusCode.OK), citedServed.Content);
            Assert.That(removedServed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), removedServed.Content);
            Assert.That(read.Attachments.Select(file => file.Filename), Is.EqualTo(new[] { "refund-total.png" }));
        });
    }

    [Test, Category("AC4"), Category("TP-017")]
    public async Task Should_ListByNumberOrNewestFirstAndFilter_When_AProjectsFindingsAreAsked()
    {
        var payment = await VerdictDoneAsync("Refund a card payment", Payments);
        var card = await VerdictDoneAsync("Pay with a saved card", Checkout);
        var loose = await VerdictDoneAsync("Cache the build in CI");
        await CutAsync(Release);
        foreach (var key in new[] { payment, card, loose })
        {
            await RunStartSheetAsync(key);
        }

        var payments = await NoraRuns.StartAsync(Release, RecBodies.Start(Payments), Cancellation);
        var noArea = await NoraRuns.StartAsync(Release, RecBodies.Start(null), Cancellation);
        async Task<Finding> Record(Guid runId, CaseBody report)
        {
            var recorded = await NoraFindings.CreateAsync(Release, RecBodies.Record(runId, report), Cancellation);
            await SqlAsync("UPDATE release_finding SET created_at = created_at - interval '1 minute'");
            return recorded;
        }

        var one = await Record(payments.Id, RecBodies.Bug().With("foundInKey", payment).With("stackId", Backend.Stack));
        var two = await Record(payments.Id, RecBodies.Question().With("foundInKey", payment));
        var three = await Record(payments.Id, RecBodies.Bug("Closed one"));
        var four = await Record(payments.Id, RecBodies.Bug("Logged one").With("foundInKey", card));
        await Record(noArea.Id, RecBodies.Bug("No area one"));
        await NoraFindings.AssignAsync(Release, one.Id, RecBodies.Assign(World.Manager.Id, one.RowVersion), Cancellation);
        await NoraFindings.AssignAsync(Release, two.Id, RecBodies.Assign(null, two.RowVersion), Cancellation);
        await SqlAsync(
            """
            UPDATE release_finding SET status = 'CLOSED', close_reason = 'CANNOT_REPRODUCE', close_note = 'Gone.',
                closed_by = @user, closed_at = @at WHERE id = @id
            """,
            ("user", Nora.Id),
            ("at", TargetNow),
            ("id", three.Id));
        await SqlAsync(
            """
            UPDATE release_finding SET status = 'LOGGED', outcome = 'NEW_BUG', issue_id = found_in_issue_id,
                verified_by = @user, verified_at = @at WHERE id = @id
            """,
            ("user", Nora.Id),
            ("at", TargetNow),
            ("id", four.Id));
        async Task<string> Listed(params (string Name, string Value)[] query)
        {
            var page = await NoraFindings.ListAsync(World.Project, query, Cancellation);
            return $"{string.Join(',', page.Items.Select(finding => finding.Number))} of {page.Total}";
        }

        var ofRelease = await Listed(("releaseId", Release.ToString("D")));
        var ofProject = await Listed();
        var open = await Listed(("status", "OPEN"));
        var logged = await Listed(("status", "LOGGED"));
        var closed = await Listed(("status", "CLOSED"));
        var questions = await Listed(("kind", "QUESTION"));
        var maras = await Listed(("ownerId", World.Manager.Id.ToString("D")));
        var unowned = await Listed(("unowned", "true"));
        var ofBackend = await Listed(("stackId", Backend.Stack.ToString("D")));
        var foundInPayment = await Listed(("issueKey", payment));
        var inPayments = await Listed(("areaId", Payments.ToString("D")));
        var inCheckout = await Listed(("areaId", Checkout.ToString("D")));
        var inNoArea = await Listed(("noArea", "true"));
        var second = await NoraFindings.ListAsync(World.Project, [("page", "1"), ("size", "2")], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ofRelease, Is.EqualTo("1,2,3,4,5 of 5"), "releaseId");
            Assert.That(ofProject, Is.EqualTo("5,4,3,2,1 of 5"), "no query");
            Assert.That(open, Is.EqualTo("5,2,1 of 3"), "status=OPEN");
            Assert.That(logged, Is.EqualTo("4 of 1"), "status=LOGGED");
            Assert.That(closed, Is.EqualTo("3 of 1"), "status=CLOSED");
            Assert.That(questions, Is.EqualTo("2 of 1"), "kind=QUESTION");
            Assert.That(maras, Is.EqualTo("1 of 1"), "ownerId");
            Assert.That(unowned, Is.EqualTo("2 of 1"), "unowned");
            Assert.That(ofBackend, Is.EqualTo("1 of 1"), "stackId");
            Assert.That(foundInPayment, Is.EqualTo("2,1 of 2"), "issueKey");
            Assert.That(inPayments, Is.EqualTo("3,2,1 of 3"), "areaId of Payments");
            Assert.That(inCheckout, Is.EqualTo("4 of 1"), "the found-in issue's area over the run's");
            Assert.That(inNoArea, Is.EqualTo("5 of 1"), "noArea");
            Assert.That(second.Items.Select(finding => finding.Number), Is.EqualTo(new[] { 3, 2 }), "page=1&size=2");
            Assert.That(second.Page, Is.EqualTo(1));
            Assert.That(second.Size, Is.EqualTo(2));
            Assert.That(second.Total, Is.EqualTo(5));
        });
    }

    [Test, Category("AC5"), Category("TP-018")]
    public async Task Should_LeaveItToItsRecorderUntilAPersonAssignsAnotherOrNobody_When_TheOwnerChanges()
    {
        var (_, run) = await RecCutAndRunAsync();
        var finding = await NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, RecBodies.Bug()), Cancellation);

        var assigned = await MemberFindings.AssignAsync(
            Release, finding.Id, RecBodies.Assign(World.Manager.Id, finding.RowVersion), Cancellation);
        var unassigned = await MemberFindings.AssignAsync(
            Release, finding.Id, RecBodies.Assign(null, assigned.RowVersion), Cancellation);
        var stale = await MemberFindings.AssignRawAsync(
            Release, finding.Id, RecBodies.Assign(World.Manager.Id, finding.RowVersion), Cancellation);
        var toAStranger = await MemberFindings.AssignRawAsync(
            Release, finding.Id, RecBodies.Assign(World.NoGrant.Id, unassigned.RowVersion), Cancellation);

        var read = await NoraFindings.GetAsync(Release, finding.Id, Cancellation);
        AssertProblem(stale, HttpStatusCode.Conflict, "finding-changed");
        Assert.Multiple(() =>
        {
            Assert.That(finding.Owner?.Id, Is.EqualTo(Nora.Id), "the recorder");
            Assert.That(assigned.Owner?.Id, Is.EqualTo(World.Manager.Id));
            Assert.That(assigned.RowVersion, Is.EqualTo(finding.RowVersion + 1));
            Assert.That(unassigned.Owner, Is.Null);
            Assert.That(unassigned.RowVersion, Is.GreaterThan(assigned.RowVersion));
            Assert.That(toAStranger.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), toAStranger.Content);
            Assert.That(read.Owner, Is.Null);
        });
    }

    [Test, Category("AC5"), Category("TP-019")]
    public async Task Should_KeepNotesInOrderWithAuthorAndRun_When_NotesAreAdded()
    {
        var (_, run) = await RecCutAndRunAsync();
        var finding = await NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, RecBodies.Bug()), Cancellation);
        var later = await NoraRuns.StartAsync(Release, RecBodies.Start(Payments), Cancellation);
        var elsewhere = await RecRunElsewhereAsync();

        var first = await RecAs(NoraAssistant).NoteAsync(Release, finding.Id, RecBodies.Note("seen again", later.Id), Cancellation);
        await SqlAsync("UPDATE release_finding_note SET created_at = created_at - interval '1 minute'");
        var before = (await NoraFindings.GetAsync(Release, finding.Id, Cancellation)).Notes;
        var second = await MemberFindings.NoteAsync(Release, finding.Id, RecBodies.Note("confirmed"), Cancellation);
        var foreignRun = await MemberFindings.NoteRawAsync(
            Release, finding.Id, RecBodies.Note("seen elsewhere", elsewhere.Id), Cancellation);

        var notes = (await NoraFindings.GetAsync(Release, finding.Id, Cancellation)).Notes;
        Assert.That(notes.Select(note => note.Id), Is.EqualTo(new[] { first.Id, second.Id }), foreignRun.Content);
        Assert.Multiple(() =>
        {
            Assert.That(foreignRun.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), foreignRun.Content);
            Assert.That(notes[0].Body, Is.EqualTo("seen again"));
            Assert.That(notes[0].CreatedBy.Id, Is.EqualTo(Nora.Id));
            Assert.That(notes[0].ByAssistant, Is.True);
            Assert.That(notes[0].RunId, Is.EqualTo(later.Id));
            Assert.That(notes[0].RunNumber, Is.EqualTo(2));
            Assert.That(notes[1].Body, Is.EqualTo("confirmed"));
            Assert.That(notes[1].CreatedBy.Id, Is.EqualTo(World.Member.Id));
            Assert.That(notes[1].ByAssistant, Is.False);
            Assert.That(notes[1].RunId, Is.Null);
            Assert.That(notes[1].RunNumber, Is.Null);
            Assert.That(before.Select(note => (note.Id, note.Body, note.CreatedAt)), Is.EqualTo(new[]
            {
                (notes[0].Id, notes[0].Body, notes[0].CreatedAt),
            }));
        });
    }

    [Test, Category("AC9"), Category("TP-020")]
    public async Task Should_RecordWhoRuledAndCommentTheFoundInIssue_When_APersonTurnsAQuestionIntoABug()
    {
        var (key, run) = await RecCutAndRunAsync();
        var report = RecBodies.Question().With("foundInKey", key);
        var question = await NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, report), Cancellation);
        var unplaced = await NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, RecBodies.Question()), Cancellation);
        var ruling = report.Copy().With("kind", "BUG").With("expected", Ruled).With("decidedBy", Ruling);
        var issues = Api.Issues(World.Member.Token);

        var noExpected = await MemberFindings.UpdateRawAsync(
            Release, question.Id, RecBodies.Update(ruling, question.RowVersion).Without("expected"), Cancellation);
        var noDecidedBy = await MemberFindings.UpdateRawAsync(
            Release, question.Id, RecBodies.Update(ruling, question.RowVersion).Without("decidedBy"), Cancellation);
        var untouched = await MemberFindings.GetAsync(Release, question.Id, Cancellation);
        var commentsBefore = await issues.CommentsAsync(key, Cancellation);
        var ruled = await MemberFindings.UpdateAsync(
            Release, question.Id, RecBodies.Update(ruling, question.RowVersion), Cancellation);
        var comments = await issues.CommentsAsync(key, Cancellation);
        var unplacedRuled = await MemberFindings.UpdateAsync(
            Release, unplaced.Id, RecBodies.Update(ruling.Copy().Without("foundInKey"), unplaced.RowVersion), Cancellation);
        var commentsAfter = await issues.CommentsAsync(key, Cancellation);
        var audit = await Access.AuditRowsAsync(World.Company, "release.finding_ruled", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(noExpected.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), noExpected.Content);
            Assert.That(noDecidedBy.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), noDecidedBy.Content);
            Assert.That(untouched.Kind, Is.EqualTo(FindingKind.QUESTION));
            Assert.That(untouched.RowVersion, Is.EqualTo(question.RowVersion));
            Assert.That(commentsBefore, Is.Empty);
            Assert.That(ruled.Kind, Is.EqualTo(FindingKind.BUG));
            Assert.That(ruled.RuledBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(ruled.RuledAt, Is.Not.Null);
            Assert.That(unplacedRuled.Kind, Is.EqualTo(FindingKind.BUG));
            Assert.That(unplacedRuled.RuledBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(commentsAfter, Has.Count.EqualTo(1), "a question with no found-in issue comments nothing");
            Assert.That(audit, Has.Count.EqualTo(2));
        });
        Assert.That(comments, Has.Count.EqualTo(1));
        Assert.That(
            comments[0].Body,
            Does.Match(
                @"Finding 1 of Backend 2\.4\.0 ruled a bug\.[\s\S]*A refund of 0\.00 EUR is refused\."
                + @"[\s\S]*Source: Ruling by Milo, 2026-12-23"));
    }

    [Test, Category("AC12"), Category("TP-021")]
    public async Task Should_KeepTheFirstText_When_TwoUpdatesStartFromOneRowVersion()
    {
        var (_, run) = await RecCutAndRunAsync();
        var finding = await NoraFindings.CreateAsync(Release, RecBodies.Record(run.Id, RecBodies.Bug()), Cancellation);
        var mine = RecBodies.Bug().With("actual", "Sent with no approver.");
        var theirs = RecBodies.Bug().With("actual", "No approver dialog.");

        var first = await RecAs(World.Manager).UpdateAsync(
            Release, finding.Id, RecBodies.Update(mine, finding.RowVersion), Cancellation);
        var second = await MemberFindings.UpdateRawAsync(
            Release, finding.Id, RecBodies.Update(theirs, finding.RowVersion), Cancellation);

        var read = await NoraFindings.GetAsync(Release, finding.Id, Cancellation);
        AssertProblem(second, HttpStatusCode.Conflict, "finding-changed");
        Assert.Multiple(() =>
        {
            Assert.That(first.RowVersion, Is.GreaterThan(finding.RowVersion));
            Assert.That(read.Actual, Is.EqualTo("Sent with no approver."));
            Assert.That(read.RowVersion, Is.EqualTo(first.RowVersion));
        });
    }

    [Test, Category("AC13"), Category("TP-022")]
    public async Task Should_RecordNothing_When_TheReleaseIsClosedOrStillOpen()
    {
        var (key, run) = await RecCutAndRunAsync();
        var next = await StackRows.OpenReleaseIdAsync(World.Company, Backend.Stack, Cancellation);
        var onTheOpenOne = Ids.NewId();
        await SqlAsync(
            """
            INSERT INTO runbook_run (id, company_id, project_id, release_id, area_id, part, number, status, started_by, build, environment)
            SELECT @id, company_id, project_id, @release, area_id, part, number, status, started_by, build, environment
              FROM runbook_run WHERE id = @run
            """,
            ("id", onTheOpenOne),
            ("release", next),
            ("run", run.Id));

        var open = await NoraFindings.CreateRawAsync(next, RecBodies.Record(onTheOpenOne, RecBodies.Bug()), Cancellation);
        await RunStartCloseAsync(key);
        var closed = await NoraFindings.CreateRawAsync(Release, RecBodies.Record(run.Id, RecBodies.Bug()), Cancellation);
        var listed = await NoraFindings.ListAsync(World.Project, [], Cancellation);

        AssertProblem(open, HttpStatusCode.UnprocessableEntity, "release-not-cut");
        AssertProblem(closed, HttpStatusCode.UnprocessableEntity, "release-frozen");
        Assert.That(listed.Items, Is.Empty);
    }

    [Test, Category("AC13"), Category("AC3"), Category("TP-023")]
    public async Task Should_StillCompleteAndNoteButKeepItsFiles_When_TheReleaseHasClosed()
    {
        var (key, run) = await RecCutAndRunAsync();
        var log = await RecDraftAsync(Nora, "api.log", "text/plain", "own log");
        var finding = await NoraFindings.CreateAsync(
            Release,
            RecBodies.Record(
                run.Id, new CaseBody().With("title", "Half written").With("kind", "BUG").With("draftIds", new[] { log })),
            Cancellation);
        await RunStartCloseAsync(key);

        var completed = await NoraFindings.UpdateAsync(
            Release, finding.Id, RecBodies.Update(RecBodies.Bug(), finding.RowVersion), Cancellation);
        var noted = await NoraFindings.NoteRawAsync(Release, finding.Id, RecBodies.Note("shipped anyway"), Cancellation);
        var removal = await NoraFindings.RemoveFileRawAsync(Release, finding.Id, log, Cancellation);
        var served = await NoraFindings.FileRawAsync(Release, finding.Id, log, null, Cancellation);

        AssertProblem(removal, HttpStatusCode.UnprocessableEntity, "release-frozen");
        Assert.Multiple(() =>
        {
            Assert.That(completed.Missing, Is.Empty);
            Assert.That(completed.Actual, Is.EqualTo(RecBodies.Actual));
            Assert.That(noted.StatusCode, Is.EqualTo(HttpStatusCode.Created), noted.Content);
            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
            Assert.That(served.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("own log")));
        });
    }

    private RecFindingClient RecAs(StackActor actor) => new(Api, actor.Token);

    /// <summary>One issue of <c>Payments</c> cut with its sheet entry, and Nora's run of that part: the issue's key and the run.</summary>
    private async Task<(string Key, RunbookRun Run)> RecCutAndRunAsync()
    {
        var keys = await RunStartCutAsync("Refund a card payment");
        return (keys[0], await NoraRuns.StartAsync(Release, RecBodies.Start(Payments), Cancellation));
    }

    /// <summary>Nora's run in another release of the project: stack <c>Frontend</c>'s, cut with one issue.</summary>
    private async Task<RunbookRun> RecRunElsewhereAsync()
    {
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var button = await TaskInAsync(frontend, "Receipt download button", Payments);
        await DoneAsync(button);
        await CutAsync(frontend.Release);
        await ManagerPacks.SaveAsync(frontend.Release, button, PackEntryBodies.Entry(RunStartBodies.Sheet), Cancellation);
        return await NoraRuns.StartAsync(frontend.Release, RecBodies.Start(Payments), Cancellation);
    }

    /// <summary>A draft of <paramref name="content"/> uploaded by <paramref name="actor"/> in the project.</summary>
    private async Task<Guid> RecDraftAsync(StackActor actor, string filename, string contentType, string content)
    {
        var draft = await Api.Uploads(actor.Token).DraftAsync(
            World.Project, filename, contentType, Encoding.UTF8.GetBytes(content), Cancellation);
        return draft.Id;
    }

    /// <summary>The file was uploaded a minute earlier: the harness clock stands still, and a finding lists files oldest first.</summary>
    private Task RecAgeFileAsync(Guid attachmentId) =>
        SqlAsync("UPDATE attachment SET created_at = created_at - interval '1 minute' WHERE id = @id", ("id", attachmentId));
}
