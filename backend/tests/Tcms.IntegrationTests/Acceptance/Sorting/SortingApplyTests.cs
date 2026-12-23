using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// Plan 040: what <c>apply</c> may write (AC8, AC9, AC10), an issue changed during a run (AC18), who the history says sorting
/// acted as (AC19) and the limits of an <c>apply</c> (AC17).
/// </summary>
public sealed class SortingApplyTests : ApplyTest
{
    [Test, Category("AC8"), Category("TP-017"), Category("TP-019"), Category("TP-020")]
    public async Task Should_WriteAndMarkSuggested_When_TheValuesAreEmptyOrOnlySuggested()
    {
        var empty = await Flow.WaitingStoryAsync();
        var old = await Flow.WaitingStoryAsync("Old values", 1);
        var assistant = await Flow.AssistantOfAsync(World.Mila);
        await Flow.SetAsync(
            old,
            assistant.Token,
            new CaseBody().With("areaId", World.Payments).With("audienceId", World.OperatorFacing).With("summary", "Old line"));

        var outcome = await Sorting.ApplyAsync(
            World.Alpha,
            [
                ApplyAnswers.Answer(empty, area: "Checkout", audience: "Internal", summary: "New line"),
                ApplyAnswers.Answer(old, area: "Checkout", audience: "Internal", summary: "New line"),
            ],
            Cancellation);

        var issues = new[] { await ReadAsync(empty), await ReadAsync(old) };
        var written = new[] { SortingField.AREA, SortingField.AUDIENCE, SortingField.SUMMARY };
        Assert.Multiple(() =>
        {
            Assert.That(outcome.Results.Select(result => result.Set), Is.All.EquivalentTo(written), "set");
            Assert.That(issues.Select(issue => issue.Area?.Name), Is.All.EqualTo("Checkout"), "area");
            Assert.That(issues.Select(issue => issue.Audience?.Name), Is.All.EqualTo("Internal"), "audience");
            Assert.That(issues.Select(issue => issue.Summary), Is.All.EqualTo("New line"), "summary");
            Assert.That(issues.Select(issue => issue.Suggested), Is.All.EquivalentTo(written), "suggested");
        });
    }

    [Test, Category("AC8"), Category("TP-018"), Category("TP-019"), Category("TP-020")]
    public async Task Should_SkipAsConfirmedAndKeepTheValue_When_APersonConfirmedTheField()
    {
        var key = await Flow.WaitingStoryAsync();
        await Flow.ConfirmedByMilaAsync(key);

        var outcome = await Sorting.ApplyAsync(
            World.Alpha, [ApplyAnswers.Answer(key, area: "Checkout", audience: "Customer facing", summary: "Other")], Cancellation);

        var result = outcome.Results.Single();
        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(result.Set, Is.Empty, "set");
            Assert.That(
                result.Skipped.Select(skip => (skip.Field, skip.Reason)),
                Is.EquivalentTo(new (SortingField?, SortingSkipReason)[]
                {
                    (SortingField.AREA, SortingSkipReason.Confirmed),
                    (SortingField.AUDIENCE, SortingSkipReason.Confirmed),
                    (SortingField.SUMMARY, SortingSkipReason.Confirmed),
                }),
                "skipped");
            Assert.That(issue.Area?.Name, Is.EqualTo("Payments"), "area");
            Assert.That(issue.Audience?.Name, Is.EqualTo("Internal"), "audience");
            Assert.That(issue.Summary, Is.EqualTo("Kept by Mila"), "summary");
            Assert.That(issue.Suggested, Is.Empty, "suggested");
        });
    }

    [Test, Category("AC8"), Category("AC9"), Category("TP-021")]
    public async Task Should_LeaveEveryFieldEmpty_When_APersonClearedIt()
    {
        var key = await Flow.WaitingStoryAsync();
        await Flow.SetAsync(
            key,
            World.Mila.Token,
            new CaseBody().With("areaId", null).With("audienceId", null).With("stackId", null).With("summary", null));

        var outcome = await Sorting.ApplyAsync(
            World.Alpha, [ApplyAnswers.Answer(key, "Payments", "Internal", "Web", "Refilled")], Cancellation);

        var result = outcome.Results.Single();
        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(result.Set, Is.Empty, "set");
            Assert.That(
                result.Skipped.Select(skip => skip.Field),
                Is.EquivalentTo(new SortingField?[]
                {
                    SortingField.AREA, SortingField.AUDIENCE, SortingField.STACK, SortingField.SUMMARY,
                }),
                "skipped fields");
            Assert.That(issue.Area, Is.Null, "area");
            Assert.That(issue.Audience, Is.Null, "audience");
            Assert.That(issue.Stack, Is.Null, "stack");
            Assert.That(issue.Summary, Is.Null, "summary");
            Assert.That(issue.Suggested, Is.Empty, "suggested");
        });
    }

    [Test, Category("AC8"), Category("TP-013")]
    public async Task Should_FillAgain_When_ATokenClearedTheValue()
    {
        var key = await Flow.WaitingStoryAsync();
        var assistant = await Flow.AssistantOfAsync(World.Mila);
        await Flow.SetAsync(key, assistant.Token, new CaseBody().With("areaId", null).With("summary", null));

        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, area: "Payments", summary: "Refilled")], Cancellation);

        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(issue.Area?.Name, Is.EqualTo("Payments"), "area");
            Assert.That(issue.Summary, Is.EqualTo("Refilled"), "summary");
            Assert.That(issue.Suggested, Is.EquivalentTo(new[] { SortingField.AREA, SortingField.SUMMARY }), "suggested");
        });
    }

    [Test, Category("AC8"), Category("TP-021")]
    public async Task Should_KeepTheConfirmedValues_When_APersonConfirmsBetweenTakeAndApply()
    {
        var key = await Flow.WaitingStoryAsync();
        var assistant = await Flow.AssistantOfAsync(World.Mila);
        await Flow.SetAsync(
            key,
            assistant.Token,
            new CaseBody().With("areaId", World.Payments).With("audienceId", World.Internal).With("summary", "Old line"));
        await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        await Sorting.ConfirmAsync(key, Cancellation);

        var outcome = await Sorting.ApplyAsync(
            World.Alpha, [ApplyAnswers.Answer(key, area: "Checkout", audience: "Customer facing", summary: "New line")], Cancellation);

        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(
                outcome.Results.Single().Skipped.Select(skip => skip.Reason),
                Is.EqualTo(new[] { SortingSkipReason.Confirmed, SortingSkipReason.Confirmed, SortingSkipReason.Confirmed }),
                "skipped");
            Assert.That(issue.Area?.Name, Is.EqualTo("Payments"), "area");
            Assert.That(issue.Audience?.Name, Is.EqualTo("Internal"), "audience");
            Assert.That(issue.Summary, Is.EqualTo("Old line"), "summary");
        });
    }

    [Test, Category("AC8"), Category("TP-075")]
    public async Task Should_SkipAsNotFoundAndApplyTheRest_When_AnIssueIsDeletedOrMissing()
    {
        var live = await Flow.WaitingStoryAsync();
        var deleted = await Flow.WaitingStoryAsync("Deleted", 1);
        await Seed.SoftDeleteIssueRowAsync(World.Company, deleted, Cancellation);

        var outcome = await Sorting.ApplyAsync(
            World.Alpha,
            [
                ApplyAnswers.Answer(deleted, summary: "Gone"),
                ApplyAnswers.Answer("ALP-999", summary: "Never was"),
                ApplyAnswers.Answer(live, summary: "Applied"),
            ],
            Cancellation);

        var issue = await ReadAsync(live);
        var byKey = outcome.Results.ToDictionary(result => result.Key);
        Assert.Multiple(() =>
        {
            Assert.That(byKey[deleted].Skipped.Select(skip => skip.Reason), Is.EqualTo(new[] { SortingSkipReason.NotFound }), deleted);
            Assert.That(byKey["ALP-999"].Skipped.Select(skip => skip.Reason), Is.EqualTo(new[] { SortingSkipReason.NotFound }), "ALP-999");
            Assert.That(issue.Summary, Is.EqualTo("Applied"), "the live issue");
        });
    }

    [Test, Category("AC9"), Category("TP-075")]
    public async Task Should_SkipAsUnknownValueAndApplyTheRest_When_TheAudienceOrStackIsUnknown()
    {
        var key = await Flow.WaitingStoryAsync();

        var outcome = await Sorting.ApplyAsync(
            World.Alpha, [ApplyAnswers.Answer(key, area: "Payments", audience: "Everyone", stack: "Mobile")], Cancellation);

        var issue = await ReadAsync(key);
        var audiences = await Api.Classification(World.Mara.Token).DimensionAsync(World.Alpha, "audience", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                outcome.Results.Single().Skipped.Select(skip => (skip.Field, skip.Reason)),
                Is.EquivalentTo(new (SortingField?, SortingSkipReason)[]
                {
                    (SortingField.AUDIENCE, SortingSkipReason.UnknownValue),
                    (SortingField.STACK, SortingSkipReason.UnknownValue),
                }),
                "skipped");
            Assert.That(issue.Area?.Name, Is.EqualTo("Payments"), "area");
            Assert.That(issue.Audience, Is.Null, "audience");
            Assert.That(issue.Stack, Is.Null, "stack");
            Assert.That(audiences.Values, Has.Count.EqualTo(3), "audiences");
        });
    }

    [Test, Category("AC9"), Category("TP-022"), Category("TP-024")]
    public async Task Should_FillAnEmptyStackAndLeaveTheReleaseAlone_When_SortingNamesOne()
    {
        var key = await Flow.WaitingStoryAsync();

        var outcome = await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, stack: "Web")], Cancellation);

        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.Results.Single().Set, Is.EqualTo(new[] { SortingField.STACK }), "set");
            Assert.That(issue.Stack?.Name, Is.EqualTo("Web"), "stack");
            Assert.That(issue.Suggested, Does.Contain(SortingField.STACK), "suggested");
            Assert.That(issue.Release, Is.Null, "release");
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    [Category("AC9"), Category("TP-022")]
    public async Task Should_KeepTheStackAsAlreadySet_When_AnyoneSetIt(bool setByAPerson)
    {
        var key = await Flow.WaitingStoryAsync();
        var assistant = await Flow.AssistantOfAsync(World.Mila);
        await Flow.SetAsync(key, setByAPerson ? World.Mila.Token : assistant.Token, new CaseBody().With("stackId", World.Api));

        var outcome = await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, stack: "Web")], Cancellation);

        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(
                outcome.Results.Single().Skipped.Select(skip => (skip.Field, skip.Reason)),
                Is.EqualTo(new (SortingField?, SortingSkipReason)[] { (SortingField.STACK, SortingSkipReason.AlreadySet) }),
                "skipped");
            Assert.That(issue.Stack?.Name, Is.EqualTo("API"), "stack");
        });
    }

    [Test, Category("AC9"), Category("TP-023")]
    public async Task Should_GiveAnEpicEverythingButAStack_When_SortingAnswersAllFour()
    {
        var epic = await Flow.IssueAsync("Epic", World.Alpha, new CaseBody().With("title", "Checkout rework"));
        await Probe.WaitingAsync(epic, 0, Cancellation);

        var outcome = await Sorting.ApplyAsync(
            World.Alpha, [ApplyAnswers.Answer(epic, "Payments", "Internal", "Web", "Rework")], Cancellation);

        var issue = await ReadAsync(epic);
        Assert.Multiple(() =>
        {
            Assert.That(
                outcome.Results.Single().Set,
                Is.EquivalentTo(new[] { SortingField.AREA, SortingField.AUDIENCE, SortingField.SUMMARY }),
                "set");
            Assert.That(
                outcome.Results.Single().Skipped.Select(skip => (skip.Field, skip.Reason)),
                Is.EqualTo(new (SortingField?, SortingSkipReason)[] { (SortingField.STACK, SortingSkipReason.Epic) }),
                "skipped");
            Assert.That(issue.Stack, Is.Null, "stack");
        });
    }

    [Test, Category("AC9"), Category("TP-025")]
    public async Task Should_LeaveTheMergeWaiting_When_SortingGivesTheStackItWaitsFor()
    {
        var key = await Flow.WaitingStoryAsync();
        await Probe.MergeWaitingForStackAsync(key, Cancellation);

        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, stack: "Web")], Cancellation);

        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(issue.Stack?.Name, Is.EqualTo("Web"), "stack");
            Assert.That(issue.MergeWaiting, Is.EqualTo(MergeWaitingReason.NEEDS_STACK), "mergeWaiting");
            Assert.That(issue.Release, Is.Null, "release");
        });
    }

    [TestCase("CUT")]
    [TestCase("CLOSED")]
    [Category("AC10"), Category("TP-026"), Category("TP-027")]
    public async Task Should_ChangeNothing_When_TheIssueIsInAFrozenRelease(string status)
    {
        var key = await Flow.WaitingStoryAsync();
        await Flow.FreezeAsync(key, status);
        var before = await ReadAsync(key);

        var outcome = await Sorting.ApplyAsync(
            World.Alpha, [ApplyAnswers.Answer(key, "Payments", "Internal", "Web", "Frozen out")], Cancellation);

        var result = outcome.Results.Single();
        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(result.Set, Is.Empty, "set");
            Assert.That(result.Skipped.Select(skip => skip.Reason).Distinct(), Is.EqualTo(new[] { SortingSkipReason.Frozen }), "skipped");
            Assert.That(issue.Area, Is.Null, "area");
            Assert.That(issue.Audience, Is.Null, "audience");
            Assert.That(issue.Summary, Is.Null, "summary");
            Assert.That(issue.ProposedArea, Is.Null, "proposedArea");
            Assert.That(issue.Stack?.Id, Is.EqualTo(before.Stack?.Id), "stack");
            Assert.That(issue.Suggested, Is.EqualTo(before.Suggested), "suggested: what was unconfirmed before, and nothing more");
        });
    }

    [Test, Category("AC10"), Category("TP-028")]
    public async Task Should_StopWaitingWithoutHandingOut_When_TheIssueIsFrozenOrHasNothingToFill()
    {
        var frozen = await Flow.WaitingStoryAsync("Frozen", 0);
        var full = await Flow.WaitingStoryAsync("Full", 1);
        var open = await Flow.WaitingStoryAsync("Open", 2);
        await Flow.FreezeAsync(frozen, "CUT");
        await Flow.ConfirmedByMilaAsync(full);

        var batch = await Sorting.TakeAsync(World.Alpha, null, Cancellation);

        var issues = new[] { await ReadAsync(frozen), await ReadAsync(full) };
        Assert.Multiple(() =>
        {
            Assert.That(batch.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { open }), "handed out");
            Assert.That(issues.Select(issue => issue.SortingPending), Is.All.False, "sortingPending");
        });
    }

    [Test, Category("AC10"), Category("TP-028")]
    public async Task Should_NotStartWaiting_When_AFrozenIssueIsEdited()
    {
        var key = await Flow.StoryAsync();
        await Flow.FreezeAsync(key, "CUT");
        await Probe.NothingWaitsAsync(Cancellation);

        await Flow.SetAsync(key, World.Mila.Token, new CaseBody().With("title", "Renamed while frozen"));
        var batch = await Sorting.TakeAsync(World.Alpha, null, Cancellation);

        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(issue.Title, Is.EqualTo("Renamed while frozen"), "the edit is saved");
            Assert.That(issue.SortingPending, Is.False, "sortingPending");
            Assert.That(batch.Issues, Is.Empty, "handed out");
        });
    }

    [Test, Category("AC18"), Category("TP-072")]
    public async Task Should_WriteAndKeepWaiting_When_TheIssueChangedAfterItWasTaken()
    {
        var key = await Flow.WaitingStoryAsync();
        var taken = (await Sorting.TakeAsync(World.Alpha, null, Cancellation)).Issues.Single();
        await Flow.SetAsync(key, World.Mila.Token, new CaseBody().With("title", "Refunds fail for any amount"));

        await Sorting.ApplyAsync(
            World.Alpha, [ApplyAnswers.Answer(key, summary: "Sorted from the old title", revision: taken.Revision)], Cancellation);

        var issue = await ReadAsync(key);
        var again = (await Sorting.TakeAsync(World.Alpha, null, Cancellation)).Issues.Single();
        Assert.Multiple(() =>
        {
            Assert.That(issue.Summary, Is.EqualTo("Sorted from the old title"), "written");
            Assert.That(issue.SortingPending, Is.True, "still waiting");
            Assert.That(again.Key, Is.EqualTo(key), "handed out again");
            Assert.That(again.Revision, Is.Not.EqualTo(taken.Revision), "new revision");
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    [Category("AC18"), Category("TP-072")]
    public async Task Should_EndTheWait_When_TheRevisionIsUnchangedOrAbsent(bool sendsRevision)
    {
        var key = await Flow.WaitingStoryAsync();
        var taken = (await Sorting.TakeAsync(World.Alpha, null, Cancellation)).Issues.Single();

        await Sorting.ApplyAsync(
            World.Alpha,
            [ApplyAnswers.Answer(key, summary: "Sorted", revision: sendsRevision ? taken.Revision : null)],
            Cancellation);

        var issue = await ReadAsync(key);
        Assert.That(issue.SortingPending, Is.False);
    }

    [Test, Category("AC19"), Category("TP-069")]
    public async Task Should_RecordTheFieldsAndTheMemberActedAs_When_AnAssistantAppliesSorting()
    {
        var key = await Flow.WaitingStoryAsync();
        var assistant = await Flow.AssistantOfAsync(World.Mila);

        await new ApplyClient(Api, assistant.Token).ApplyAsync(
            World.Alpha,
            [ApplyAnswers.Answer(key, area: "Payments", audience: "Internal", summary: "Part refunds work again")],
            Cancellation);

        var sorting = (await Probe.HistoryAsync(key, Cancellation)).Where(row => row.ActorTokenId is not null).ToList();
        var changes = string.Join(" ", sorting.Select(row => row.Changes));
        Assert.Multiple(() =>
        {
            Assert.That(sorting, Is.Not.Empty, "a history row for sorting");
            Assert.That(sorting.Select(row => row.ActorUserId), Is.All.EqualTo(World.Mila.Id), "acted as");
            Assert.That(changes, Does.Contain("area").IgnoreCase, "area in the changes");
            Assert.That(changes, Does.Contain("audience").IgnoreCase, "audience in the changes");
            Assert.That(changes, Does.Contain("summary").IgnoreCase, "summary in the changes");
        });
    }

    [Test, Category("AC17"), Category("TP-081"), Category("TP-083")]
    public async Task Should_ApplyAll_When_TwentyResultsCarryA200CharacterSummary()
    {
        var keys = await Flow.WaitingStoriesAsync(20);
        var longest = new string('x', 200);

        var outcome = await Sorting.ApplyAsync(
            World.Alpha, keys.Select(key => ApplyAnswers.Answer(key, summary: longest)).ToList(), Cancellation);

        var last = await ReadAsync(keys[19]);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.Results, Has.Count.EqualTo(20), "results");
            Assert.That(last.Summary, Is.EqualTo(longest), "stored");
        });
    }

    [Test, Category("AC17"), Category("TP-081")]
    public async Task Should_Answer400AndApplyNothing_When_ThereAreTwentyOneResults()
    {
        var keys = await Flow.WaitingStoriesAsync(21);

        var response = await Sorting.ApplyRawAsync(
            World.Alpha, keys.Select(key => ApplyAnswers.Answer(key, summary: "Too many")).ToList(), Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        var first = await ReadAsync(keys[0]);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(problem.Status, Is.EqualTo(400), "problem status");
            Assert.That(first.Summary, Is.Null, "nothing applied");
        });
    }

    [Test, Category("AC17"), Category("TP-083")]
    public async Task Should_Answer400AndApplyNothing_When_OneSummaryIs201Characters()
    {
        var keys = await Flow.WaitingStoriesAsync(2);

        var response = await Sorting.ApplyRawAsync(
            World.Alpha,
            [ApplyAnswers.Answer(keys[0], summary: "Fine"), ApplyAnswers.Answer(keys[1], summary: new string('x', 201))],
            Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        var first = await ReadAsync(keys[0]);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(problem.Status, Is.EqualTo(400), "problem status");
            Assert.That(first.Summary, Is.Null, "nothing applied");
        });
    }

    [Test, Category("AC17"), Category("TP-082")]
    public async Task Should_Answer400_When_ThereAreNoResults()
    {
        var response = await Sorting.ApplyRawAsync(World.Alpha, [], Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(problem.Status, Is.EqualTo(400), "problem status");
        });
    }
}
