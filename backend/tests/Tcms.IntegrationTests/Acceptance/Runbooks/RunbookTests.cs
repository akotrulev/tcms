using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// An area's runbook: its notes and tests, their history, who may write them and what writing them leaves alone (spec
/// <c>docs/specs/2026-12-20-runbooks-and-runs-design.md</c>, AC1, AC2, AC3, AC19 and AC22; scenarios TP-006–012 and TP-014 of
/// <c>docs/test-plans/045-runbooks-and-runs.md</c>).
/// </summary>
public sealed class RunbookTests : RunbookAcceptanceTest
{
    [Test, Category("AC1"), Category("TP-006")]
    public async Task Should_MakeOneRunbookPerAreaWithItsFirstSave_When_AnAreaAndNoAreaHaveNone()
    {
        var emptyPayments = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);
        var emptyNoArea = await MemberRunbooks.GetAsync(World.Project, null, Cancellation);
        var none = await MemberRunbooks.ListAsync(World.Project, Cancellation);

        await MemberRunbooks.AddTestAsync(
            World.Project, Payments, RunbookBodies.Test("Refund above the limit", "Refund 500.01 EUR."), Cancellation);
        await MemberRunbooks.SetNotesAsync(World.Project, null, RunbookBodies.Notes("No area notes"), Cancellation);
        var payments = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);
        var noArea = await MemberRunbooks.GetAsync(World.Project, null, Cancellation);
        var listed = await MemberRunbooks.ListAsync(World.Project, Cancellation);
        var audited = await RunbookAuditAsync();

        Assert.Multiple(() =>
        {
            Assert.That((emptyPayments.AreaId, emptyPayments.AreaName), Is.EqualTo(((Guid?)Payments, "Payments")));
            Assert.That(emptyPayments.Notes, Is.Null);
            Assert.That(emptyPayments.Tests, Is.Empty);
            Assert.That((emptyNoArea.AreaId, emptyNoArea.AreaName), Is.EqualTo(((Guid?)null, (string?)null)));
            Assert.That(emptyNoArea.Notes, Is.Null);
            Assert.That(emptyNoArea.Tests, Is.Empty);
            Assert.That(none, Is.Empty);
            Assert.That(payments.Notes, Is.Null);
            Assert.That(payments.Tests.Select(test => test.Key), Is.EqualTo(new[] { "T1" }));
            Assert.That(noArea.Notes?.Body, Is.EqualTo("No area notes"));
            Assert.That(noArea.Tests, Is.Empty, "No area's runbook is its own");
            Assert.That(
                listed.Select(runbook => (runbook.AreaId, runbook.AreaName, runbook.TestCount, runbook.LastRunAt)),
                Is.EquivalentTo(new (Guid?, string?, int, DateTimeOffset?)[]
                {
                    (Payments, "Payments", 1, null),
                    (null, null, 0, null),
                }));
            Assert.That(audited.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id, World.Member.Id }));
        });
    }

    [Test, Category("AC1"), Category("TP-007")]
    public async Task Should_KeepARetiredTestAndNeverReuseItsKey_When_ATestIsChangedRetiredAndRestored()
    {
        var refund = await FileAsync("Task", "Refund a card payment", Payments);
        var receipt = await FileAsync("Task", "Email the receipt", Payments);
        await Seed.CaseAsync(World.Company, World.Project, new CaseRow("STK-TC-1", 1, "Refund a card"), Cancellation);
        var added = await MemberRunbooks.AddTestAsync(
            World.Project, Payments, RunbookBodies.Test("Refund above the limit", "Refund 500.01 EUR."), Cancellation);

        var changed = await MemberRunbooks.UpdateTestAsync(
            added.Id, RunbookBodies.LateRefund(refund, receipt, Backend.Stack, added.RevisionId, retired: false), Cancellation);
        var retired = await MemberRunbooks.UpdateTestAsync(
            added.Id, RunbookBodies.LateRefund(refund, receipt, Backend.Stack, changed.RevisionId, retired: true), Cancellation);
        var whileRetired = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);
        var listedWhileRetired = await MemberRunbooks.ListAsync(World.Project, Cancellation);
        var second = await MemberRunbooks.AddTestAsync(
            World.Project, Payments, RunbookBodies.Test("Receipt is sent", "Refund and read the mail."), Cancellation);
        var restored = await MemberRunbooks.UpdateTestAsync(
            added.Id, RunbookBodies.LateRefund(refund, receipt, Backend.Stack, retired.RevisionId, retired: false), Cancellation);
        var read = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);
        var listed = await MemberRunbooks.ListAsync(World.Project, Cancellation);
        var history = await MemberRunbooks.RevisionsAsync(World.Project, Payments, added.Id, Cancellation);

        var carries = new[]
        {
            RunbookCheck.SecondApprover.CarriedBy(refund),
            new CarriedCheck(checkId: null, checkText: null, issueKey: receipt),
        };
        Assert.Multiple(() =>
        {
            Assert.That((added.Key, added.EveryRun, added.Retired, added.StackId), Is.EqualTo(("T1", false, false, (Guid?)null)));
            Assert.That(added.Carries, Is.Empty);
            Assert.That(added.CaseKeys, Is.Empty);
            Assert.That(
                (changed.Key, changed.Title, changed.Body), Is.EqualTo(("T1", "Late refund", "Refund a payment on day 31.")));
            Assert.That((changed.EveryRun, changed.Retired, changed.StackId), Is.EqualTo((true, false, (Guid?)Backend.Stack)));
            Assert.That(changed.Carries, Is.EqualTo(carries));
            Assert.That(changed.CaseKeys, Is.EqualTo(new[] { "STK-TC-1" }));
            Assert.That(retired.Retired, Is.True);
            Assert.That(
                whileRetired.Tests.Select(test => (test.Key, test.Title, test.Retired)),
                Is.EqualTo(new[] { ("T1", "Late refund", true) }),
                "a retired test stays readable");
            Assert.That(listedWhileRetired.Select(runbook => runbook.TestCount), Is.EqualTo(new[] { 0 }));
            Assert.That(second.Key, Is.EqualTo("T2"));
            Assert.That(
                (restored.Retired, restored.Title, restored.Body), Is.EqualTo((false, "Late refund", "Refund a payment on day 31.")));
            Assert.That(restored.Carries, Is.EqualTo(carries));
            Assert.That(restored.CaseKeys, Is.EqualTo(new[] { "STK-TC-1" }));
            Assert.That(read.Tests.Select(test => (test.Key, test.Retired)), Is.EqualTo(new[] { ("T1", false), ("T2", false) }));
            Assert.That(
                (read.Tests[0].EveryRun, read.Tests[0].StackId), Is.EqualTo((true, (Guid?)Backend.Stack)), "T1 as read back");
            Assert.That(read.Tests[0].Carries, Is.EqualTo(carries));
            Assert.That(read.Tests[0].CaseKeys, Is.EqualTo(new[] { "STK-TC-1" }));
            Assert.That(listed.Select(runbook => runbook.TestCount), Is.EqualTo(new[] { 2 }));
            Assert.That(
                history.Select(revision => revision.Id),
                Is.EqualTo(new[] { restored.RevisionId, retired.RevisionId, changed.RevisionId, added.RevisionId }),
                "every save keeps the text before it");
        });
    }

    [Test, Category("AC2"), Category("TP-008")]
    public async Task Should_KeepEveryEarlierTextAndRestoreOne_When_APersonAndAnAssistantWriteTheSameTexts()
    {
        var refund = await FileAsync("Task", "Refund a card payment", Payments);
        var first = await ManagerRunbooks.AddTestAsync(
            World.Project,
            Payments,
            RunbookBodies.Test("Refund above the limit", "Mara's text")
                .With("carries", new[] { RunbookBodies.Carry(refund, RunbookCheck.SecondApprover) }),
            Cancellation);
        var firstNotes = await ManagerRunbooks.SetNotesAsync(
            World.Project, Payments, RunbookBodies.Notes("Mara's notes"), Cancellation);
        var other = await ManagerRunbooks.AddTestAsync(
            World.Project, Payments, RunbookBodies.Test("Late refund", "Refund on day 31."), Cancellation);
        var changed = await AssistantRunbooks.UpdateTestAsync(
            first.Id,
            RunbookBodies.Test("Refund limit", "Assistant's text")
                .With("carries", new[] { RunbookBodies.Carry(refund, RunbookCheck.LateRefusal) })
                .With("replaces", first.RevisionId),
            Cancellation);
        var changedNotes = await AssistantRunbooks.SetNotesAsync(
            World.Project, Payments, RunbookBodies.Notes("Assistant's notes", firstNotes.RevisionId), Cancellation);

        var history = await MemberRunbooks.RevisionsAsync(World.Project, Payments, first.Id, Cancellation);
        var notesHistory = await MemberRunbooks.RevisionsAsync(World.Project, Payments, null, Cancellation);
        var restored = await MemberRunbooks.UpdateTestAsync(
            first.Id, RunbookBodies.Restoring(history[^1], changed.RevisionId), Cancellation);
        var restoredNotes = await MemberRunbooks.SetNotesAsync(
            World.Project, Payments, RunbookBodies.Notes(notesHistory[^1].Body, changedNotes.RevisionId), Cancellation);
        var after = await MemberRunbooks.RevisionsAsync(World.Project, Payments, first.Id, Cancellation);
        var notesAfter = await MemberRunbooks.RevisionsAsync(World.Project, Payments, null, Cancellation);
        var read = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);

        var original = new[] { RunbookCheck.SecondApprover.CarriedBy(refund) };
        Assert.Multiple(() =>
        {
            Assert.That(
                history.Select(revision => (revision.Title, revision.Body)),
                Is.EqualTo(new[] { ("Refund limit", "Assistant's text"), ("Refund above the limit", "Mara's text") }));
            Assert.That(history.Select(revision => revision.Id), Is.EqualTo(new[] { changed.RevisionId, first.RevisionId }));
            Assert.That(
                history.Select(revision => (revision.WrittenBy.Id, revision.ByAssistant)),
                Is.EqualTo(new[] { (World.Member.Id, true), (World.Manager.Id, false) }));
            Assert.That(history.Select(revision => revision.WrittenAt), Is.EqualTo(new[] { TargetNow, TargetNow }));
            Assert.That(history[0].Carries, Is.EqualTo(new[] { RunbookCheck.LateRefusal.CarriedBy(refund) }));
            Assert.That(history[^1].Carries, Is.EqualTo(original));
            Assert.That(
                notesHistory.Select(revision => (revision.Title, revision.Body)),
                Is.EqualTo(new[] { ((string?)null, "Assistant's notes"), (null, "Mara's notes") }));
            Assert.That(
                notesHistory.Select(revision => revision.Id),
                Is.EqualTo(new[] { changedNotes.RevisionId, firstNotes.RevisionId }));
            Assert.That(
                notesHistory.Select(revision => (revision.WrittenBy.Id, revision.ByAssistant)),
                Is.EqualTo(new[] { (World.Member.Id, true), (World.Manager.Id, false) }));
            Assert.That(
                (restored.Title, restored.Body, restored.ByAssistant),
                Is.EqualTo(("Refund above the limit", "Mara's text", false)));
            Assert.That(restored.Carries, Is.EqualTo(original));
            Assert.That(restoredNotes.Body, Is.EqualTo("Mara's notes"));
            Assert.That(
                after.Select(revision => revision.Body), Is.EqualTo(new[] { "Mara's text", "Assistant's text", "Mara's text" }));
            Assert.That(
                notesAfter.Select(revision => revision.Body),
                Is.EqualTo(new[] { "Mara's notes", "Assistant's notes", "Mara's notes" }));
            Assert.That(
                read.Tests.Where(test => test.Id == other.Id).Select(test => (test.Body, test.RevisionId)),
                Is.EqualTo(new[] { ("Refund on day 31.", other.RevisionId) }),
                "restoring one test leaves the rest");
        });
    }

    [Test, Category("AC2"), Category("TP-009")]
    public async Task Should_TellTheSecondSaverAndKeepTheFirstText_When_TwoSaveFromOneReading()
    {
        var test = await MemberRunbooks.AddTestAsync(
            World.Project, Payments, RunbookBodies.Test("Late refund", "Day 31."), Cancellation);
        await MemberRunbooks.SetNotesAsync(World.Project, Payments, RunbookBodies.Notes("First notes"), Cancellation);
        var read = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);
        var readTest = read.Tests.Single().RevisionId;
        var readNotes = read.Notes?.RevisionId;

        await MemberRunbooks.UpdateTestAsync(
            test.Id, RunbookBodies.Test("Late refund", "Milo's text").With("replaces", readTest), Cancellation);
        var lost = await ManagerRunbooks.UpdateTestRawAsync(
            test.Id, RunbookBodies.Test("Late refund", "Mara's text").With("replaces", readTest), Cancellation);
        await MemberRunbooks.SetNotesAsync(World.Project, Payments, RunbookBodies.Notes("Milo's notes", readNotes), Cancellation);
        var lostNotes = await ManagerRunbooks.SetNotesRawAsync(
            World.Project, Payments, RunbookBodies.Notes("Mara's notes", readNotes), Cancellation);
        var blind = await ManagerRunbooks.SetNotesRawAsync(
            World.Project, Payments, RunbookBodies.Notes("Mara's notes"), Cancellation);
        var standing = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);
        var retried = await ManagerRunbooks.UpdateTestAsync(
            test.Id,
            RunbookBodies.Test("Late refund", "Mara's text").With("replaces", standing.Tests.Single().RevisionId),
            Cancellation);
        var retriedNotes = await ManagerRunbooks.SetNotesAsync(
            World.Project, Payments, RunbookBodies.Notes("Mara's notes", standing.Notes?.RevisionId), Cancellation);

        Assert.Multiple(() =>
        {
            AssertProblem(lost, HttpStatusCode.Conflict, "runbook-changed");
            AssertProblem(lostNotes, HttpStatusCode.Conflict, "runbook-changed");
            AssertProblem(blind, HttpStatusCode.Conflict, "runbook-changed");
            Assert.That(standing.Tests.Select(stored => stored.Body), Is.EqualTo(new[] { "Milo's text" }));
            Assert.That(standing.Notes?.Body, Is.EqualTo("Milo's notes"));
            Assert.That(retried.Body, Is.EqualTo("Mara's text"), "a save over the current revision lands");
            Assert.That(retriedNotes.Body, Is.EqualTo("Mara's notes"));
        });
    }

    [Test, Category("AC3"), Category("TP-010")]
    public async Task Should_LetAMemberReadAndEditAndRefuseACiCredential_When_NoAiIsConnected()
    {
        var empty = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);
        var notes = await MemberRunbooks.SetNotesAsync(
            World.Project, Payments, RunbookBodies.Notes("Use the sandbox shop."), Cancellation);
        var test = await MemberRunbooks.AddTestAsync(
            World.Project, Payments, RunbookBodies.Test("Late refund", "Day 31."), Cancellation);
        var changed = await MemberRunbooks.UpdateTestAsync(
            test.Id, RunbookBodies.Test("Late refund", "Day 32.").With("replaces", test.RevisionId), Cancellation);
        var history = await MemberRunbooks.RevisionsAsync(World.Project, Payments, test.Id, Cancellation);

        var ci = await RunbookSweep.AnswersAsync(
            RunbooksAs(World.Ci), World.Project, Payments, changed, notes.RevisionId, Cancellation);
        var after = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(empty.Tests, Is.Empty);
            Assert.That((notes.Body, notes.ByAssistant), Is.EqualTo(("Use the sandbox shop.", false)));
            Assert.That(notes.WrittenBy.Id, Is.EqualTo(World.Member.Id));
            Assert.That((changed.Body, changed.ByAssistant), Is.EqualTo(("Day 32.", false)));
            Assert.That(history.Select(revision => revision.Body), Is.EqualTo(new[] { "Day 32.", "Day 31." }));
            Assert.That(ci, Is.EqualTo(RunbookSweepAnswers.Every(HttpStatusCode.Forbidden)));
            Assert.That(after.Notes?.Body, Is.EqualTo("Use the sandbox shop."));
            Assert.That(after.Tests.Select(stored => stored.Body), Is.EqualTo(new[] { "Day 32." }));
        });
    }

    [Test, Category("AC19"), Category("TP-011")]
    public async Task Should_LeaveTheTestRepositoryAsItWasAndRefuseForeignReferences_When_ARunbookIsWritten()
    {
        var repository = await RunbookRepositoryProbe.SeedAsync(
            Seed, Api, World.Manager.Token, World.Company, World.Project, TargetNow, Cancellation);
        var issues = Api.Issues(World.Manager.Token);
        var taskType = await issues.TypeIdAsync(World.OtherProject, "Task", Cancellation);
        var foreign = (await issues.CreateAsync(IssueBodies.New(World.OtherProject, taskType, "Elsewhere"), Cancellation)).Key;
        var before = await repository.ReadAsync(Cancellation);

        await MemberRunbooks.SetNotesAsync(World.Project, Payments, RunbookBodies.Notes("Use the sandbox shop."), Cancellation);
        var test = await MemberRunbooks.AddTestAsync(
            World.Project,
            Payments,
            RunbookBodies.Test("Late refund", "Day 31.").With("caseKeys", new[] { "STK-TC-1" }),
            Cancellation);
        await AssistantRunbooks.UpdateTestAsync(
            test.Id,
            RunbookBodies.Test("Late refund", "Day 32.")
                .With("caseKeys", new[] { "STK-TC-1" })
                .With("replaces", test.RevisionId),
            Cancellation);
        var unknownCase = await MemberRunbooks.AddTestRawAsync(
            World.Project,
            Payments,
            RunbookBodies.Test("Unknown case", "Day 31.").With("caseKeys", new[] { "XYZ-TC-1" }),
            Cancellation);
        var foreignStack = await MemberRunbooks.AddTestRawAsync(
            World.Project, Payments, RunbookBodies.Test("Foreign stack", "Day 31.").With("stackId", World.OtherMain), Cancellation);
        var foreignIssue = await MemberRunbooks.AddTestRawAsync(
            World.Project,
            Payments,
            RunbookBodies.Test("Foreign issue", "Day 31.").With("carries", new[] { RunbookBodies.CarryIssue(foreign) }),
            Cancellation);
        var after = await repository.ReadAsync(Cancellation);
        var runbook = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.Select(read => read.Status), Is.All.EqualTo(HttpStatusCode.OK));
            Assert.That(after, Is.EqualTo(before), "no case, test run or report changed");
            Assert.That(runbook.Tests.Select(stored => stored.Title), Is.EqualTo(new[] { "Late refund" }));
            Assert.That(runbook.Tests.SelectMany(stored => stored.CaseKeys), Is.EqualTo(new[] { "STK-TC-1" }));
            Assert.That(unknownCase.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), unknownCase.Content);
            Assert.That(ApiClient.ErrorFields(unknownCase), Is.Not.Empty, unknownCase.Content);
            Assert.That(foreignStack.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), foreignStack.Content);
            Assert.That(ApiClient.ErrorFields(foreignStack), Does.Contain("stackId"), foreignStack.Content);
            Assert.That(foreignIssue.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), foreignIssue.Content);
            Assert.That(ApiClient.ErrorFields(foreignIssue), Is.Not.Empty, foreignIssue.Content);
        });
    }

    [Test, Category("AC22"), Category("TP-012")]
    public async Task Should_GiveTheWritingMaterialItsAreasRunbook_When_EarlierReleasesLeftOne()
    {
        var refund = await VerdictDoneAsync("Refund a card payment", Payments);
        await VerdictDoneAsync("Delete stale sessions nightly");
        await VerdictDoneAsync("Search payments", Search);
        await CutAsync(Release);
        await MemberRunbooks.SetNotesAsync(World.Project, Payments, RunbookBodies.Notes("Payments notes"), Cancellation);
        await MemberRunbooks.AddTestAsync(
            World.Project,
            Payments,
            RunbookBodies.Test("Refund above the limit", "Refund 500.01 EUR.")
                .With("carries", new[] { RunbookBodies.Carry(refund, RunbookCheck.SecondApprover) }),
            Cancellation);
        var late = await MemberRunbooks.AddTestAsync(
            World.Project, Payments, RunbookBodies.Test("Late refund", "Day 31."), Cancellation);
        await MemberRunbooks.UpdateTestAsync(
            late.Id,
            RunbookBodies.Test("Late refund", "Day 31.").With("retired", true).With("replaces", late.RevisionId),
            Cancellation);
        await MemberRunbooks.SetNotesAsync(World.Project, null, RunbookBodies.Notes("No area notes"), Cancellation);
        await MemberRunbooks.AddTestAsync(
            World.Project, null, RunbookBodies.Test("Sessions expire", "Run the nightly job."), Cancellation);

        var payments = (await AssistantPacks.MaterialAsync(Release, Payments, 1, Cancellation)).Runbook;
        var noArea = (await AssistantPacks.MaterialAsync(Release, null, 1, Cancellation)).Runbook;
        var search = (await AssistantPacks.MaterialAsync(Release, Search, 1, Cancellation)).Runbook;

        Assert.Multiple(() =>
        {
            Assert.That(payments?.Notes, Is.EqualTo("Payments notes"));
            Assert.That(
                payments?.Tests.Select(test => (test.Key, test.Title, test.Body)),
                Is.EqualTo(new[] { ("T1", "Refund above the limit", "Refund 500.01 EUR.") }),
                "the retired test is left out");
            Assert.That(
                payments?.Tests.SelectMany(test => test.Carries),
                Is.EqualTo(new[] { RunbookCheck.SecondApprover.CarriedBy(refund) }));
            Assert.That(noArea?.Notes, Is.EqualTo("No area notes"));
            Assert.That(
                noArea?.Tests.Select(test => (test.Key, test.Title, test.Body)),
                Is.EqualTo(new[] { ("T1", "Sessions expire", "Run the nightly job.") }));
            Assert.That(search, Is.Null, "an area with no runbook");
        });
    }

    [Test, Category("AC1"), Category("TP-014")]
    public async Task Should_GiveEachTestItsOwnKeyInOneRunbook_When_TwoAreAddedAtOnceToAnAreaWithNone()
    {
        var added = await Task.WhenAll(
            MemberRunbooks.AddTestRawAsync(
                World.Project, Payments, RunbookBodies.Test("Refund above the limit", "Refund 500.01 EUR."), Cancellation),
            ManagerRunbooks.AddTestRawAsync(
                World.Project, Payments, RunbookBodies.Test("Late refund", "Day 31."), Cancellation));
        var read = await MemberRunbooks.GetAsync(World.Project, Payments, Cancellation);
        var listed = await MemberRunbooks.ListAsync(World.Project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                added.Select(response => response.StatusCode),
                Is.EqualTo(new[] { HttpStatusCode.Created, HttpStatusCode.Created }),
                string.Join(Environment.NewLine, added.Select(response => response.Content)));
            Assert.That(read.Tests.Select(test => test.Key), Is.EqualTo(new[] { "T1", "T2" }));
            Assert.That(
                read.Tests.Select(test => test.Title), Is.EquivalentTo(new[] { "Refund above the limit", "Late refund" }));
            Assert.That(
                listed.Select(runbook => (runbook.AreaId, runbook.TestCount)), Is.EqualTo(new[] { ((Guid?)Payments, 2) }));
        });
    }
}
