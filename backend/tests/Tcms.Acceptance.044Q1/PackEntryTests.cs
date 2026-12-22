using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// Writing a sheet entry: who holds it, who may overwrite it, what a save changes (spec
/// <c>docs/specs/2026-12-20-area-packs-design.md</c>, AC5, AC6, AC7, AC12, AC16 and AC19; cases <c>docs/test-cases/044-area-packs.md</c>).
/// </summary>
public sealed class PackEntryTests : PackEntryTest
{
    [Test, Category("AC5"), Category("TP-008")]
    public async Task Should_RefuseAnAssistantsSaveAndKeepTheText_When_APersonHoldsTheEntry()
    {
        var key = (await PackEntryCutAsync("Staff refund list"))[0];
        var held = await MemberPacks.SaveAsync(Release, key, PackEntryBodies.Entry("Nora's line"), Cancellation);

        var own = await AssistantPacks.SaveRawAsync(Release, key, PackEntryBodies.Entry("overwrite"), Cancellation);
        var another = await PackEntryAs(World.ManagerAssistant).SaveRawAsync(
            Release, key, PackEntryBodies.Entry("overwrite", held.Entry?.LockVersion), Cancellation);
        var after = await PackEntryReadAsync(key, Payments);

        Assert.Multiple(() =>
        {
            Assert.That(held.Entry?.Held, Is.True);
            AssertProblem(own, HttpStatusCode.Conflict, "entry-held");
            AssertProblem(another, HttpStatusCode.Conflict, "entry-held");
            Assert.That(after.Entry?.Body, Is.EqualTo("Nora's line"));
            Assert.That(after.Entry?.Held, Is.True);
            Assert.That(after.Entry?.EditedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(after.Entry?.LockVersion, Is.EqualTo(held.Entry?.LockVersion));
        });
    }

    [Test, Category("AC5"), Category("TP-009")]
    public async Task Should_LetOneTokenSaveThroughAHold_When_ARedraftWasAskedFor()
    {
        var keys = await PackEntryCutAsync("Staff refund list", "Cache the build in CI");
        var (rewrittenKey, keptKey) = (keys[0], keys[1]);
        await MemberPacks.SaveAsync(Release, rewrittenKey, PackEntryBodies.Entry("Nora's line"), Cancellation);
        var held = await MemberPacks.SaveAsync(Release, keptKey, PackEntryBodies.Entry("Nora's line"), Cancellation);
        await PackEntryAskRedraftAsync(rewrittenKey);
        await PackEntryAskRedraftAsync(keptKey);

        var asked = await PackEntryReadAsync(rewrittenKey, Payments);
        var rewritten = await AssistantPacks.SaveAsync(Release, rewrittenKey, PackEntryBodies.Entry("draft two"), Cancellation);
        var mine = await MemberPacks.SaveAsync(
            Release, rewrittenKey, PackEntryBodies.Entry("mine", rewritten.Entry?.LockVersion), Cancellation);
        var usedUp = await AssistantPacks.SaveRawAsync(Release, rewrittenKey, PackEntryBodies.Entry("draft three"), Cancellation);
        var keptByAPerson = await MemberPacks.SaveAsync(
            Release, keptKey, PackEntryBodies.Entry("Nora again", held.Entry?.LockVersion), Cancellation);
        var withdrawn = await AssistantPacks.SaveRawAsync(Release, keptKey, PackEntryBodies.Entry("draft two"), Cancellation);
        var kept = await PackEntryReadAsync(keptKey, Payments);

        Assert.Multiple(() =>
        {
            Assert.That(asked.Entry?.RedraftRequested, Is.True);
            Assert.That(rewritten.Entry?.Body, Is.EqualTo("draft two"));
            Assert.That(rewritten.Entry?.Held, Is.False, "a token's write through a hold ends it");
            Assert.That(rewritten.Entry?.EditedBy, Is.Null);
            Assert.That(rewritten.Entry?.RedraftRequested, Is.False);
            Assert.That(rewritten.Entry?.WrittenBy.Id, Is.EqualTo(World.Member.Id));
            Assert.That(mine.Entry?.Held, Is.True);
            AssertProblem(usedUp, HttpStatusCode.Conflict, "entry-held");
            Assert.That(keptByAPerson.Entry?.Held, Is.True);
            Assert.That(keptByAPerson.Entry?.RedraftRequested, Is.False, "a person's save withdraws the request");
            AssertProblem(withdrawn, HttpStatusCode.Conflict, "entry-held");
            Assert.That(kept.Entry?.Body, Is.EqualTo("Nora again"));
        });
    }

    [Test, Category("AC6"), Category("TP-010")]
    public async Task Should_SayDraftedOrEditedByWhomAndWhen_When_ATokenAndThenAPersonWriteTheEntry()
    {
        var key = (await PackEntryCutAsync("Staff refund list"))[0];

        var drafted = await AssistantPacks.SaveAsync(Release, key, PackEntryBodies.Entry("draft one"), Cancellation);
        await PackEntryLetTimePassAsync();
        var aged = await PackEntryReadAsync(key, Payments);
        await ManagerPacks.SaveAsync(
            Release, key, PackEntryBodies.Entry("Refunds list shows 25 rows a page.", aged.Entry?.LockVersion), Cancellation);
        var edited = await PackEntryReadAsync(key, Payments);

        Assert.Multiple(() =>
        {
            Assert.That(drafted.Entry?.Held, Is.False);
            Assert.That(drafted.Entry?.WrittenBy.Id, Is.EqualTo(World.Member.Id), "the assistant writes as its owner");
            Assert.That(drafted.Entry?.WrittenAt, Is.EqualTo(TargetNow));
            Assert.That(drafted.Entry?.EditedBy, Is.Null);
            Assert.That(edited.Entry?.Body, Is.EqualTo("Refunds list shows 25 rows a page."));
            Assert.That(edited.Entry?.Held, Is.True);
            Assert.That(edited.Entry?.EditedBy?.Id, Is.EqualTo(World.Manager.Id));
            Assert.That(edited.Entry?.WrittenBy.Id, Is.EqualTo(World.Manager.Id));
            Assert.That(aged.Entry?.WrittenAt, Is.EqualTo(TargetNow.AddMinutes(-1)));
            Assert.That(edited.Entry?.WrittenAt, Is.EqualTo(TargetNow), "the save's time, not the draft's");
        });
    }

    [Test, Category("AC7"), Category("TP-011")]
    public async Task Should_TellTheSecondSaverAndKeepTheFirstText_When_TwoPeopleSaveFromOneReading()
    {
        var key = (await PackEntryCutAsync("Staff refund list"))[0];
        await AssistantPacks.SaveAsync(Release, key, PackEntryBodies.Entry("draft one"), Cancellation);
        var read = (await PackEntryReadAsync(key, Payments)).Entry?.LockVersion;

        await MemberPacks.SaveAsync(Release, key, PackEntryBodies.Entry("Milo's version", read), Cancellation);
        var stale = await ManagerPacks.SaveRawAsync(Release, key, PackEntryBodies.Entry("Mara's version", read), Cancellation);
        var blind = await ManagerPacks.SaveRawAsync(Release, key, PackEntryBodies.Entry("Mara's version"), Cancellation);
        var standing = await PackEntryReadAsync(key, Payments);
        var retried = await ManagerPacks.SaveAsync(
            Release, key, PackEntryBodies.Entry("Mara's version", standing.Entry?.LockVersion), Cancellation);

        Assert.Multiple(() =>
        {
            AssertProblem(stale, HttpStatusCode.Conflict, "entry-changed");
            AssertProblem(blind, HttpStatusCode.Conflict, "entry-changed");
            Assert.That(standing.Entry?.Body, Is.EqualTo("Milo's version"));
            Assert.That(standing.Entry?.EditedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(retried.Entry?.Body, Is.EqualTo("Mara's version"));
            Assert.That(retried.Entry?.EditedBy?.Id, Is.EqualTo(World.Manager.Id));
        });
    }

    [Test, Category("AC12"), Category("TP-012")]
    public async Task Should_ShowTheEntryOnThePage_When_AnAssistantReadsThePackAndItsMaterialAndSaves()
    {
        var story = await FileAsync("Story", "Refund a card payment", Payments);
        var task = await FileAsync("Sub-task", "Refund endpoint", parentKey: story);
        await InAsync(story, Backend);
        await InAsync(task, Backend);
        await DoneAsync(story);
        await DoneAsync(task);
        var other = await VerdictDoneAsync("Staff refund list", Payments);
        await CutAsync(Release);

        var pack = await AssistantPacks.PackAsync(Release, Payments, 1, Cancellation);
        var material = await AssistantPacks.MaterialAsync(Release, Payments, 1, Cancellation);
        var version = material.Issues.Single(issue => issue.Key == story).MaterialVersion;
        await AssistantPacks.SaveAsync(
            Release, story, PackEntryBodies.Entry("Refunds go back to the card.").With("materialVersion", version), Cancellation);
        var onThePage = await PackEntryReadAsync(story, Payments);
        var contents = await ContentsAsync(Release);
        var listedTask = await AssistantPacks.SaveRawAsync(Release, task, PackEntryBodies.Entry("A task's sheet"), Cancellation);
        var ci = await PackEntryAs(World.Ci).SaveRawAsync(Release, other, PackEntryBodies.Entry("From CI"), Cancellation);
        var untouched = await PackEntryReadAsync(other, Payments);

        Assert.Multiple(() =>
        {
            Assert.That(pack.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { story, other }));
            Assert.That(pack.Issues.Select(issue => issue.Entry), Is.All.Null);
            Assert.That(material.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { story, other }));
            Assert.That(onThePage.Entry?.Body, Is.EqualTo("Refunds go back to the card."));
            Assert.That(onThePage.Entry?.Held, Is.False);
            Assert.That(onThePage.Entry?.WrittenBy.Id, Is.EqualTo(World.Member.Id));
            Assert.That(onThePage.Entry?.ChangedSince, Is.False);
            Assert.That(
                contents.ReleaseAreas.Where(area => area.AreaId == Payments).Select(area => (area.SheetWritten, area.SheetTotal)),
                Is.EqualTo(new[] { (1, 2) }),
                "a story and its task are one");
            AssertProblem(listedTask, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            Assert.That(ci.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), ci.Content);
            Assert.That(untouched.Entry, Is.Null);
        });
    }

    [Test, Category("AC16"), Category("TP-013")]
    public async Task Should_ReadCloseByEvidence_When_EveryIssueHasAnEntryAndEveryEntryIsEvidenceOnly()
    {
        var keys = await PackEntryCutAsync("Staff refund list", "Cache the build in CI");

        var noEntry = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);
        var byToken = await AssistantPacks.SaveAsync(
            Release, keys[1], PackEntryBodies.Entry("The build log proves it.").With("evidenceOnly", true), Cancellation);
        var oneMissing = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);
        var toRun = await MemberPacks.SaveAsync(Release, keys[0], PackEntryBodies.Entry("Open the refund list."), Cancellation);
        var oneToRun = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);
        var switchedOn = await MemberPacks.SaveAsync(
            Release,
            keys[0],
            PackEntryBodies.Entry("A test proves it.", toRun.Entry?.LockVersion).With("evidenceOnly", true),
            Cancellation);
        var all = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);
        await MemberPacks.SaveAsync(
            Release, keys[0], PackEntryBodies.Entry("Open the refund list.", switchedOn.Entry?.LockVersion), Cancellation);
        var switchedOff = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(byToken.Entry?.EvidenceOnly, Is.True);
            Assert.That(switchedOn.Entry?.EvidenceOnly, Is.True);
            Assert.That(noEntry.EvidenceOnly, Is.False, "no entry");
            Assert.That(oneMissing.EvidenceOnly, Is.False, "one entry missing");
            Assert.That(oneToRun.EvidenceOnly, Is.False, "one entry to run");
            Assert.That(all.EvidenceOnly, Is.True, "every entry evidence only");
            Assert.That(switchedOff.EvidenceOnly, Is.False, "one switched off");
        });
    }

    [Test, Category("AC16"), Category("TP-014")]
    public async Task Should_ReadBackAsEvidence_When_AVerdictRestsOnEvidence()
    {
        var keys = await PackEntryCutAsync("Export payments as CSV", "Reset a password by email", "Delete stale sessions nightly");
        var (passedKey, failedKey, refusedKey) = (keys[0], keys[1], keys[2]);

        await MemberVerdicts.RecordAsync(Release, passedKey, VerdictBodies.Passed(surface: "EVIDENCE"), Cancellation);
        await MemberVerdicts.RecordAsync(Release, failedKey, VerdictBodies.Failed("No CI run", surface: "EVIDENCE"), Cancellation);
        var notTested = await MemberVerdicts.RecordRawAsync(
            Release, refusedKey, VerdictBodies.Of("NOT_TESTED", "EVIDENCE", "Nothing to run", null), Cancellation);
        var contents = await ContentsAsync(Release);
        var history = await VerdictHistoryAsync(passedKey);
        var refusedHistory = await VerdictHistoryAsync(refusedKey);
        var passed = await PackEntryReadAsync(passedKey, Payments);
        var failed = await PackEntryReadAsync(failedKey, Payments);

        Assert.Multiple(() =>
        {
            Assert.That(Row(contents, passedKey).Verdict?.Checked, Is.EqualTo(CheckedSurface.EVIDENCE));
            Assert.That(Row(contents, passedKey).TestState, Is.EqualTo(IssueTestState.PASSED));
            Assert.That(Row(contents, failedKey).Verdict?.Checked, Is.EqualTo(CheckedSurface.EVIDENCE));
            Assert.That(history.Select(verdict => verdict.Checked), Is.EqualTo(new CheckedSurface?[] { CheckedSurface.EVIDENCE }));
            Assert.That(passed.Entry, Is.Null, "a verdict may rest on evidence with no sheet mark");
            Assert.That(failed.Failed?.Checked, Is.EqualTo(CheckedSurface.EVIDENCE));
            Assert.That(failed.Failed?.Note, Is.EqualTo("No CI run"));
            Assert.That(notTested.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), notTested.Content);
            Assert.That(ApiClient.ErrorFields(notTested), Does.Contain("checked"), notTested.Content);
            Assert.That(refusedHistory, Is.Empty);
        });
    }

    [Test, Category("AC19"), Category("TP-015")]
    public async Task Should_ChangeThatEntryAndNothingElse_When_ATokenSavesASheet()
    {
        var keys = await PackEntryCutAsync("Staff refund list", "Cache the build in CI");
        var (written, other) = (keys[0], keys[1]);
        var areas = new AreaClient(Api, World.Member.Token);
        await areas.SetAreaAsync(
            Release, AreaBodies.Area(Payments, 1, World.Member.Id, null).With("started", true), Cancellation);
        await ManagerPacks.NoteAsync(Release, PackEntryBodies.Note(Payments, 1, "Use the sandbox shop."), Cancellation);
        await MemberPacks.SaveAsync(Release, other, PackEntryBodies.Entry("Nora's line"), Cancellation);
        await MemberVerdicts.RecordAsync(Release, other, VerdictBodies.Passed(), Cancellation);
        await SqlAsync("UPDATE issue SET updated_at = updated_at - interval '1 minute'");
        var issues = Api.Issues(World.Member.Token);
        var issueBefore = await issues.GetAsync(written, Cancellation);
        var contentsBefore = await ContentsAsync(Release);
        var packBefore = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);

        var saved = await AssistantPacks.SaveAsync(Release, written, PackEntryBodies.Entry("draft one"), Cancellation);
        var issueAfter = await issues.GetAsync(written, Cancellation);
        var contentsAfter = await ContentsAsync(Release);
        var packAfter = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);

        var areaBefore = contentsBefore.ReleaseAreas.Single(area => area.AreaId == Payments);
        var areaAfter = contentsAfter.ReleaseAreas.Single(area => area.AreaId == Payments);
        var entryBefore = packBefore.Issues.Single(issue => issue.Key == other).Entry;
        var entryAfter = packAfter.Issues.Single(issue => issue.Key == other).Entry;
        Assert.Multiple(() =>
        {
            Assert.That(saved.Entry?.Body, Is.EqualTo("draft one"));
            Assert.That(
                (issueAfter.Title, issueAfter.Status.Name, issueAfter.UpdatedAt),
                Is.EqualTo((issueBefore.Title, issueBefore.Status.Name, issueBefore.UpdatedAt)));
            Assert.That(
                (areaAfter.Owner?.Id, areaAfter.StartedAt, areaAfter.TestState),
                Is.EqualTo((areaBefore.Owner?.Id, areaBefore.StartedAt, areaBefore.TestState)));
            Assert.That(areaAfter.Owner?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(packAfter.Note, Is.EqualTo("Use the sandbox shop."));
            Assert.That(
                (entryAfter?.Body, entryAfter?.Held, entryAfter?.LockVersion, entryAfter?.WrittenAt),
                Is.EqualTo((entryBefore?.Body, entryBefore?.Held, entryBefore?.LockVersion, entryBefore?.WrittenAt)));
            Assert.That(Row(contentsAfter, other).Verdict?.Id, Is.EqualTo(Row(contentsBefore, other).Verdict?.Id));
        });
    }
}
