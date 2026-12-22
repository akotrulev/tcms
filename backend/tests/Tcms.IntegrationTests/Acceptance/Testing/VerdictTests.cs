using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// Recording and clearing a verdict (spec <c>docs/specs/2026-12-20-test-and-close-a-release-design.md</c>, AC1, AC3, AC4, AC22 and AC23;
/// cases <c>docs/test-cases/043-test-and-close-a-release.md</c>).
/// </summary>
public sealed class VerdictTests : VerdictTest
{
    [Test, Category("AC1"), Category("TP-011")]
    public async Task Should_ShowTheResultWhoAndWhen_When_AMemberRecordsEachKindOfVerdict()
    {
        var keys = await VerdictCutAsync(3);

        var passed = await MemberVerdicts.RecordAsync(Release, keys[0], VerdictBodies.Passed(note: "Looks right"), Cancellation);
        var apiOnly = await MemberVerdicts.RecordAsync(
            Release, keys[0], VerdictBodies.Passed(passed.Verdict?.Id, "API_ONLY"), Cancellation);
        var failed = await MemberVerdicts.RecordAsync(Release, keys[1], VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        var notTested = await MemberVerdicts.RecordAsync(Release, keys[2], VerdictBodies.NotTested("No test account"), Cancellation);
        var contents = await ContentsAsync(Release);

        Assert.Multiple(() =>
        {
            Assert.That(passed.TestState, Is.EqualTo(IssueTestState.PASSED));
            Assert.That(passed.Verdict?.Result, Is.EqualTo(TestVerdictResult.PASS));
            Assert.That(passed.Verdict?.Checked, Is.EqualTo(CheckedSurface.SCREEN));
            Assert.That(passed.Verdict?.Note, Is.EqualTo("Looks right"), "a note on Passed is kept");
            Assert.That(passed.Verdict?.RecordedBy.Id, Is.EqualTo(World.Member.Id));
            Assert.That(passed.Verdict?.RecordedAt, Is.EqualTo(TargetNow));
            Assert.That(passed.Verdict?.ReleaseId, Is.EqualTo(Release));
            Assert.That(passed.Verdict?.StackName, Is.EqualTo("Backend"));
            Assert.That(passed.Verdict?.Version, Is.EqualTo("2.4.0"));
            Assert.That(passed.Verdict?.FileCount, Is.Zero);
            Assert.That(apiOnly.Verdict?.Checked, Is.EqualTo(CheckedSurface.API_ONLY));
            Assert.That(apiOnly.Verdict?.Note, Is.Null);
            Assert.That(failed.TestState, Is.EqualTo(IssueTestState.FAILED));
            Assert.That(failed.Verdict?.Result, Is.EqualTo(TestVerdictResult.FAIL));
            Assert.That(failed.Verdict?.Note, Is.EqualTo("Receipt total is wrong"));
            Assert.That(notTested.TestState, Is.EqualTo(IssueTestState.NOT_TESTED));
            Assert.That(notTested.Verdict?.Result, Is.EqualTo(TestVerdictResult.NOT_TESTED));
            Assert.That(notTested.Verdict?.Checked, Is.Null);
            Assert.That(Row(contents, keys[0]).TestState, Is.EqualTo(IssueTestState.PASSED), "the release shows it");
            Assert.That(Row(contents, keys[0]).Verdict?.Id, Is.EqualTo(apiOnly.Verdict?.Id));
            Assert.That(Row(contents, keys[1]).TestState, Is.EqualTo(IssueTestState.FAILED));
            Assert.That(Row(contents, keys[2]).Verdict?.RecordedBy.Id, Is.EqualTo(World.Member.Id));
        });
    }

    [Test, Category("AC1"), Category("TP-012")]
    public async Task Should_Answer400AndRecordNothing_When_WhatWasCheckedOrWhyIsMissing()
    {
        var key = (await VerdictCutAsync(1))[0];
        (string Case, CaseBody Body, string? Field)[] rows =
        [
            ("FAIL with no note", VerdictBodies.Of("FAIL", "SCREEN", null, null), "note"),
            ("FAIL with an empty note", VerdictBodies.Of("FAIL", "SCREEN", string.Empty, null), "note"),
            ("FAIL with a blank note", VerdictBodies.Of("FAIL", "SCREEN", "   ", null), "note"),
            ("NOT_TESTED with no note", VerdictBodies.Of("NOT_TESTED", null, null, null), "note"),
            ("PASS with no checked", VerdictBodies.Of("PASS", null, null, null), "checked"),
            ("FAIL with no checked", VerdictBodies.Of("FAIL", null, "Receipt total is wrong", null), "checked"),
            ("NOT_TESTED with checked", VerdictBodies.Of("NOT_TESTED", "SCREEN", "No test account", null), "checked"),
            ("CLEARED as a result", VerdictBodies.Of("CLEARED", null, null, null), null),
        ];

        foreach (var (name, body, field) in rows)
        {
            var response = await MemberVerdicts.RecordRawAsync(Release, key, body, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"{name}: {response.Content}");
            if (field is not null)
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain(field), $"{name}: {response.Content}");
            }
        }

        var history = await VerdictHistoryAsync(key);
        var row = await VerdictRowAsync(key);
        var status = await VerdictStatusAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(history, Is.Empty);
            Assert.That(row.TestState, Is.EqualTo(IssueTestState.TO_TEST));
            Assert.That(row.Verdict, Is.Null);
            Assert.That(status, Is.EqualTo("Done"), "no status move");
        });
    }

    [Test, Category("AC1"), Category("TP-013")]
    public async Task Should_KeepANoteOfUpTo20000Characters_And_RefuseALongerOne()
    {
        var key = (await VerdictCutAsync(1))[0];
        var longest = new string('n', 20000);

        var over = await MemberVerdicts.RecordRawAsync(Release, key, VerdictBodies.Passed(note: longest + "n"), Cancellation);
        var afterRefusal = await VerdictHistoryAsync(key);
        var kept = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Passed(note: longest), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(over.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), over.Content);
            Assert.That(ApiClient.ErrorFields(over), Does.Contain("note"), over.Content);
            Assert.That(afterRefusal, Is.Empty);
            Assert.That(kept.Verdict?.Note, Is.EqualTo(longest));
        });
    }

    [Test, Category("AC3"), Category("TP-014")]
    public async Task Should_KeepEveryEarlierVerdictWithItsNoteAndFiles_When_RecordedAgainAndCleared()
    {
        var key = (await VerdictCutAsync(1))[0];
        var file = await VerdictDraftAsync(World.Member, "shot.png", "image/png");
        var note = $"Refund is doubled\n\n![shot](attachment:{file:D})";

        var failed = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed(note), Cancellation);
        await VerdictLetTimePassAsync();
        var passed = await ManagerVerdicts.RecordAsync(Release, key, VerdictBodies.Passed(failed.Verdict?.Id), Cancellation);
        await VerdictLetTimePassAsync();
        var cleared = await MemberVerdicts.ClearAsync(Release, key, passed.Verdict?.Id, Cancellation);
        var read = await VerdictRowAsync(key);
        var again = await MemberVerdicts.RecordAsync(
            Release, key, VerdictBodies.NotTested("Env down", cleared.Verdict?.Id), Cancellation);
        var history = await VerdictHistoryAsync(key);

        Assert.That(
            history.Select(verdict => verdict.Result),
            Is.EqualTo(new[] { TestVerdictResult.NOT_TESTED, TestVerdictResult.CLEARED, TestVerdictResult.PASS, TestVerdictResult.FAIL }),
            "newest first");
        Assert.Multiple(() =>
        {
            Assert.That(cleared.TestState, Is.EqualTo(IssueTestState.TO_TEST));
            Assert.That(read.TestState, Is.EqualTo(IssueTestState.TO_TEST), "a cleared issue reads To test");
            Assert.That(read.Verdict?.Result, Is.EqualTo(TestVerdictResult.CLEARED), "the row whose id the next save names");
            Assert.That(again.TestState, Is.EqualTo(IssueTestState.NOT_TESTED), "a verdict after the clear is accepted");
            Assert.That(
                history.Select(verdict => verdict.RecordedBy.Id),
                Is.EqualTo(new[] { World.Member.Id, World.Member.Id, World.Manager.Id, World.Member.Id }));
            Assert.That(history.Select(verdict => verdict.ReleaseId), Is.All.EqualTo(Release));
            Assert.That(history[0].Note, Is.EqualTo("Env down"));
            Assert.That(history[1].Note, Is.Null);
            Assert.That(history[3].Note, Is.EqualTo(note));
            Assert.That(history[3].Attachments.Select(attachment => attachment.Id), Is.EqualTo(new[] { file }));
            Assert.That(history[0].Attachments, Is.Empty);
            Assert.That(history[2].Attachments, Is.Empty);
        });
    }

    [Test, Category("AC3"), Category("TP-015")]
    public async Task Should_Answer409CheckChangedAndAddNothing_When_TheNamedVerdictIsNotTheCurrentOne()
    {
        var keys = await VerdictCutAsync(3);
        var (twice, none, wiped) = (keys[0], keys[1], keys[2]);
        var first = await MemberVerdicts.RecordAsync(Release, twice, VerdictBodies.Passed(), Cancellation);
        var second = await MemberVerdicts.RecordAsync(Release, twice, VerdictBodies.Passed(first.Verdict?.Id, "API_ONLY"), Cancellation);
        var recorded = await MemberVerdicts.RecordAsync(Release, wiped, VerdictBodies.Passed(), Cancellation);
        var cleared = await MemberVerdicts.ClearAsync(Release, wiped, recorded.Verdict?.Id, Cancellation);

        var stale = await MemberVerdicts.RecordRawAsync(
            Release, twice, VerdictBodies.Failed("Refund is doubled", first.Verdict?.Id), Cancellation);
        var unnamed = await MemberVerdicts.RecordRawAsync(Release, twice, VerdictBodies.Failed("Refund is doubled"), Cancellation);
        var foreign = await MemberVerdicts.RecordRawAsync(
            Release, twice, VerdictBodies.Failed("Refund is doubled", recorded.Verdict?.Id), Cancellation);
        var invented = await MemberVerdicts.RecordRawAsync(
            Release, none, VerdictBodies.Failed("Refund is doubled", second.Verdict?.Id), Cancellation);
        var clearNothing = await MemberVerdicts.ClearRawAsync(Release, none, null, Cancellation);
        var clearUnknown = await MemberVerdicts.ClearRawAsync(Release, none, Ids.NewId(), Cancellation);
        var clearStale = await MemberVerdicts.ClearRawAsync(Release, twice, first.Verdict?.Id, Cancellation);
        var clearUnnamed = await MemberVerdicts.ClearRawAsync(Release, twice, null, Cancellation);
        var clearTwice = await MemberVerdicts.ClearRawAsync(Release, wiped, cleared.Verdict?.Id, Cancellation);
        var clearTheCleared = await MemberVerdicts.ClearRawAsync(Release, wiped, recorded.Verdict?.Id, Cancellation);

        var twiceHistory = await VerdictHistoryAsync(twice);
        var noneHistory = await VerdictHistoryAsync(none);
        var wipedHistory = await VerdictHistoryAsync(wiped);
        var statuses = new[] { await VerdictStatusAsync(twice), await VerdictStatusAsync(none), await VerdictStatusAsync(wiped) };
        Assert.Multiple(() =>
        {
            AssertProblem(stale, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(unnamed, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(foreign, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(invented, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(clearNothing, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(clearUnknown, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(clearStale, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(clearUnnamed, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(clearTwice, HttpStatusCode.Conflict, "check-changed");
            AssertProblem(clearTheCleared, HttpStatusCode.Conflict, "check-changed");
            Assert.That(twiceHistory.Select(verdict => verdict.Id), Is.EqualTo(new[] { second.Verdict?.Id, first.Verdict?.Id }));
            Assert.That(noneHistory, Is.Empty);
            Assert.That(wipedHistory.Select(verdict => verdict.Id), Is.EqualTo(new[] { cleared.Verdict?.Id, recorded.Verdict?.Id }));
            Assert.That(statuses, Is.All.EqualTo("Done"), "no refusal moves an issue");
        });
    }

    [Test, Category("AC3"), Category("TP-016")]
    public async Task Should_AddOneVerdict_When_TwoTestersSaveAtTheSameMoment()
    {
        var key = (await VerdictCutAsync(1))[0];
        await using var held = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, Release, "SELECT id FROM release WHERE id = @run FOR UPDATE", Cancellation);

        var passing = MemberVerdicts.RecordRawAsync(Release, key, VerdictBodies.Passed(), Cancellation);
        var failing = ManagerVerdicts.RecordRawAsync(Release, key, VerdictBodies.Failed("Refund is doubled"), Cancellation);
        await held.AwaitWaitersAsync(2, Task.WhenAll(passing, failing), Cancellation);
        await held.CommitAsync(Cancellation);
        var pass = await passing;
        var fail = await failing;

        Assert.That(
            new[] { pass.StatusCode, fail.StatusCode },
            Is.EquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }),
            $"{pass.Content} | {fail.Content}");
        var passWon = pass.StatusCode == HttpStatusCode.OK;
        var history = await VerdictHistoryAsync(key);
        var status = await VerdictStatusAsync(key);
        Assert.Multiple(() =>
        {
            AssertProblem(passWon ? fail : pass, HttpStatusCode.Conflict, "check-changed");
            Assert.That(
                history.Select(verdict => verdict.Result),
                Is.EqualTo(new[] { passWon ? TestVerdictResult.PASS : TestVerdictResult.FAIL }));
            Assert.That(status, Is.EqualTo(passWon ? "Done" : "Working"), "the status follows the saved verdict only");
        });
    }

    [Test, Category("AC1"), Category("AC18"), Category("TP-017")]
    public async Task Should_RefuseTheVerdict_When_TheReleaseIsNotCutOrTheIssueIsNotOneForTesting()
    {
        var story = await FileAsync("Story", "Order history");
        await InAsync(story, Backend);
        await DoneAsync(story);
        var task = await FileAsync("Sub-task", "History query", parentKey: story);
        await InAsync(task, Backend);
        await DoneAsync(task);
        var epic = await FileAsync("Epic", "Orders");
        var unreleased = await FileAsync("Task", "API: currency");
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var open = await TaskInAsync(frontend, "Web: refund button");
        var mobile = await Flow.StackAsync("Mobile", "1.5.0");
        var closed = await Seed.ClosedReleaseRowAsync(
            World.Company, World.Project, mobile.Stack, "1.4.0", TargetNow.AddDays(-2), TargetNow.AddDays(-1), Cancellation);
        var shipped = await FileAsync("Task", "Mobile: receipts");
        await Flow.PlaceAsync(shipped, mobile.Stack, closed, TargetNow.AddDays(-3));
        await CutAsync(Release);

        var openRecord = await MemberVerdicts.RecordRawAsync(frontend.Release, open, VerdictBodies.Passed(), Cancellation);
        var openClear = await MemberVerdicts.ClearRawAsync(frontend.Release, open, null, Cancellation);
        var closedRecord = await MemberVerdicts.RecordRawAsync(closed, shipped, VerdictBodies.Passed(), Cancellation);
        var closedClear = await MemberVerdicts.ClearRawAsync(closed, shipped, null, Cancellation);
        var onTask = await MemberVerdicts.RecordRawAsync(Release, task, VerdictBodies.Failed("Query is slow"), Cancellation);
        var onEpic = await MemberVerdicts.RecordRawAsync(Release, epic, VerdictBodies.Passed(), Cancellation);
        var onOtherRelease = await MemberVerdicts.RecordRawAsync(Release, open, VerdictBodies.Passed(), Cancellation);
        var onUnreleased = await MemberVerdicts.RecordRawAsync(Release, unreleased, VerdictBodies.Passed(), Cancellation);
        var taskHistory = await VerdictHistoryAsync(task);
        var taskStatus = await VerdictStatusAsync(task);

        Assert.Multiple(() =>
        {
            AssertProblem(openRecord, HttpStatusCode.UnprocessableEntity, "release-not-cut");
            AssertProblem(openClear, HttpStatusCode.UnprocessableEntity, "release-not-cut");
            AssertProblem(closedRecord, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(closedClear, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(onTask, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            AssertProblem(onEpic, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            AssertProblem(onOtherRelease, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            AssertProblem(onUnreleased, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            Assert.That(taskHistory, Is.Empty);
            Assert.That(taskStatus, Is.EqualTo("Done"), "no status move");
        });
    }

    [Test, Category("AC4"), Category("TP-018")]
    public async Task Should_Answer403PersonRequired_When_AnAssistantOrCiRecordsOrClears()
    {
        var keys = await VerdictCutAsync(2);
        var (tested, untested) = (keys[0], keys[1]);
        var current = await MemberVerdicts.RecordAsync(Release, tested, VerdictBodies.Passed(), Cancellation);

        foreach (var name in new[] { "ManagerAssistant", "MemberAssistant", "Ci" })
        {
            var client = VerdictsAs(Actor(name));
            var again = await client.RecordRawAsync(
                Release, tested, VerdictBodies.Failed("Refund is doubled", current.Verdict?.Id), Cancellation);
            var fresh = await client.RecordRawAsync(Release, untested, VerdictBodies.Failed("Refund is doubled"), Cancellation);
            var clear = await client.ClearRawAsync(Release, tested, current.Verdict?.Id, Cancellation);

            Assert.Multiple(() =>
            {
                AssertProblem(again, HttpStatusCode.Forbidden, "person-required");
                AssertProblem(fresh, HttpStatusCode.Forbidden, "person-required");
                AssertProblem(clear, HttpStatusCode.Forbidden, "person-required");
            });
        }

        var testedHistory = await VerdictHistoryAsync(tested);
        var untestedHistory = await VerdictHistoryAsync(untested);
        var statuses = new[] { await VerdictStatusAsync(tested), await VerdictStatusAsync(untested) };
        var recorded = await MemberVerdicts.RecordAsync(Release, untested, VerdictBodies.Passed(), Cancellation);
        var cleared = await MemberVerdicts.ClearAsync(Release, tested, current.Verdict?.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(testedHistory.Select(verdict => verdict.Id), Is.EqualTo(new[] { current.Verdict?.Id }), "nothing changed");
            Assert.That(untestedHistory, Is.Empty);
            Assert.That(statuses, Is.All.EqualTo("Done"));
            Assert.That(recorded.TestState, Is.EqualTo(IssueTestState.PASSED), "a Member's session records");
            Assert.That(cleared.TestState, Is.EqualTo(IssueTestState.TO_TEST), "and clears");
        });
    }

    [Test, Category("AC22"), Category("TP-019")]
    public async Task Should_Answer404_When_TheCallerHoldsNoGrantOrBelongsToAnotherCompany()
    {
        var key = (await VerdictCutAsync(1))[0];
        var current = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Passed(), Cancellation);

        foreach (var name in new[] { "NoGrant", "Outsider" })
        {
            var client = VerdictsAs(Actor(name));
            var record = await client.RecordRawAsync(
                Release, key, VerdictBodies.Failed("Refund is doubled", current.Verdict?.Id), Cancellation);
            var clear = await client.ClearRawAsync(Release, key, current.Verdict?.Id, Cancellation);
            var history = await client.HistoryRawAsync(Release, key, Cancellation);
            var contents = await CutsAs(Actor(name)).ContentsRawAsync(Release, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(record.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{name}: {record.Content}");
                Assert.That(clear.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{name}: {clear.Content}");
                Assert.That(history.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{name}: {history.Content}");
                Assert.That(contents.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{name}: {contents.Content}");
            });
        }

        var nobody = new VerdictClient(Api, string.Empty);
        var anonymousRecord = await nobody.RecordRawAsync(Release, key, VerdictBodies.Passed(current.Verdict?.Id), Cancellation);
        var anonymousClear = await nobody.ClearRawAsync(Release, key, current.Verdict?.Id, Cancellation);
        var anonymousHistory = await nobody.HistoryRawAsync(Release, key, Cancellation);
        var kept = await VerdictHistoryAsync(key);
        var status = await VerdictStatusAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(anonymousRecord.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), anonymousRecord.Content);
            Assert.That(anonymousClear.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), anonymousClear.Content);
            Assert.That(anonymousHistory.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), anonymousHistory.Content);
            Assert.That(kept.Select(verdict => verdict.Id), Is.EqualTo(new[] { current.Verdict?.Id }), "nothing changed");
            Assert.That(status, Is.EqualTo("Done"));
        });
    }

    [Test, Category("AC23"), Category("TP-020")]
    public async Task Should_NameWhoInTheIssueHistoryAndTheAuditTrail_When_AVerdictIsRecordedOrCleared()
    {
        var key = (await VerdictCutAsync(1))[0];
        var failed = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        await VerdictLetTimePassAsync();
        var cleared = await ManagerVerdicts.ClearAsync(Release, key, failed.Verdict?.Id, Cancellation);
        var passed = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Passed(cleared.Verdict?.Id), Cancellation);
        var refused = await VerdictsAs(World.MemberAssistant).ClearRawAsync(Release, key, passed.Verdict?.Id, Cancellation);

        var history = await VerdictRecordsAboutAsync("issue.tested", await VerdictIssueIdAsync(key));
        var audit = await Access.AuditRowsAsync(World.Company, "release.verdict_recorded", Cancellation);

        var actors = new Guid?[] { World.Member.Id, World.Manager.Id, World.Member.Id };
        Assert.Multiple(() =>
        {
            AssertProblem(refused, HttpStatusCode.Forbidden, "person-required");
            Assert.That(history.Select(row => row.ActorUserId), Is.EquivalentTo(actors), "issue.tested");
            Assert.That(history.Select(row => row.ActorTokenId), Is.All.Null);
            Assert.That(history.Select(row => row.ProjectId), Is.All.EqualTo(World.Project));
            Assert.That(audit.Select(row => row.ActorUserId), Is.EquivalentTo(actors), "release.verdict_recorded");
            Assert.That(audit.Select(row => row.ActorTokenId), Is.All.Null);
            Assert.That(audit.Select(row => row.ProjectId), Is.All.EqualTo(World.Project));
        });
    }
}
