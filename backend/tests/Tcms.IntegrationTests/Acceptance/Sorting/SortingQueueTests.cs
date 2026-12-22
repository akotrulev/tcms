using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>Plan 040: queueing unsorted issues (AC16), the batch a run is handed (AC17) and whose issues it reaches (AC20).</summary>
public sealed class SortingQueueTests : ApplyTest
{
    [Test, Category("AC16"), Category("TP-062"), Category("TP-063")]
    public async Task Should_QueueExactlyTheIssuesMissingAFillableValue_When_AMemberSortsUnsorted()
    {
        var empty = await Flow.StoryAsync("A all empty");
        var noAudience = await Flow.StoryAsync("B audience empty");
        var noSummary = await Flow.StoryAsync("C summary empty");
        var alsoEmpty = await Flow.StoryAsync("D from before AI");
        var noStack = await Flow.StoryAsync("E stack empty");
        var cut = await Flow.StoryAsync("F empty in a cut release");
        var closed = await Flow.StoryAsync("G empty in a closed release");
        var deleted = await Flow.StoryAsync("H deleted");
        var cleared = await Flow.StoryAsync("I all four cleared");
        var epic = await Flow.IssueAsync("Epic", World.Alpha, new CaseBody().With("title", "J epic"));
        var suggested = await Flow.StoryAsync("K all four suggested");
        var assistant = await Flow.AssistantOfAsync(World.Mila);
        await Flow.ConfirmedByMilaAsync(noAudience);
        await Flow.SetAsync(noAudience, assistant.Token, new CaseBody().With("audienceId", null));
        await Flow.ConfirmedByMilaAsync(noSummary);
        await Flow.SetAsync(noSummary, assistant.Token, new CaseBody().With("summary", null));
        await Flow.ConfirmedByMilaAsync(noStack);
        await Flow.SetAsync(noStack, assistant.Token, new CaseBody().With("stackId", null));
        await Flow.FreezeAsync(cut, "CUT");
        await Flow.FreezeAsync(closed, "CLOSED");
        await Seed.SoftDeleteIssueRowAsync(World.Company, deleted, Cancellation);
        await Flow.SetAsync(
            cleared,
            World.Mila.Token,
            new CaseBody().With("areaId", null).With("audienceId", null).With("stackId", null).With("summary", null));
        await Flow.SetAsync(
            epic,
            World.Mila.Token,
            new CaseBody().With("areaId", World.Payments).With("audienceId", World.Internal).With("summary", "Epic summary"));
        await Flow.SetAsync(
            suggested,
            assistant.Token,
            new CaseBody()
                .With("areaId", World.Payments)
                .With("audienceId", World.Internal)
                .With("stackId", World.Web)
                .With("summary", "Suggested"));
        await Probe.NothingWaitsAsync(Cancellation);

        var result = await Sorting.RequestAsync(World.Alpha, Cancellation);

        var queued = new[]
        {
            await ReadAsync(empty), await ReadAsync(noAudience), await ReadAsync(noSummary), await ReadAsync(alsoEmpty),
            await ReadAsync(noStack),
        };
        var left = new[]
        {
            await ReadAsync(cut), await ReadAsync(closed), await ReadAsync(cleared), await ReadAsync(epic), await ReadAsync(suggested),
        };
        Assert.Multiple(() =>
        {
            Assert.That(result.Queued, Is.EqualTo(5), "queued");
            Assert.That(queued.Where(issue => !issue.SortingPending).Select(issue => issue.Title), Is.Empty, "should wait and do not");
            Assert.That(left.Where(issue => issue.SortingPending).Select(issue => issue.Title), Is.Empty, "wait and should not");
        });
    }

    [Test, Category("AC16"), Category("TP-062")]
    public async Task Should_QueueNone_When_NoIssueIsMissingAValue()
    {
        var complete = await Flow.StoryAsync();
        await Flow.ConfirmedByMilaAsync(complete);
        await Probe.NothingWaitsAsync(Cancellation);

        var result = await Sorting.RequestAsync(World.Alpha, Cancellation);

        var issue = await ReadAsync(complete);
        Assert.Multiple(() =>
        {
            Assert.That(result.Queued, Is.Zero, "queued");
            Assert.That(issue.SortingPending, Is.False, "sortingPending");
        });
    }

    [Test, Category("AC16"), Category("TP-064")]
    public async Task Should_Answer404_When_APersonWithNoGrantSortsUnsorted()
    {
        var response = await new ApplyClient(Api, World.Nina.Token).RequestRawAsync(World.Alpha, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test, Category("AC17"), Category("TP-066")]
    public async Task Should_HandOutTheTwentyLongestWaitingThenTheTwentyFirst_When_TwentyOneWait()
    {
        var keys = await Flow.WaitingStoriesAsync(21);

        var first = await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        await Sorting.ApplyAsync(
            World.Alpha,
            first.Issues.Select(issue => ApplyAnswers.Answer(issue.Key, summary: "Sorted", revision: issue.Revision)).ToList(),
            Cancellation);
        var second = await Sorting.TakeAsync(World.Alpha, null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.Issues.Select(issue => issue.Key), Is.EqualTo(keys.Take(20)), "first batch");
            Assert.That(first.Remaining, Is.EqualTo(1), "remaining after the first");
            Assert.That(second.Issues.Select(issue => issue.Key), Is.EqualTo(keys.Skip(20)), "second batch");
            Assert.That(second.Remaining, Is.Zero, "remaining after the second");
        });
    }

    [TestCase(1, 1, 2)]
    [TestCase(20, 3, 0)]
    [Category("AC17"), Category("TP-066")]
    public async Task Should_HandOutUpToTheLimit_When_ALimitIsGiven(int limit, int handed, int remaining)
    {
        var keys = await Flow.WaitingStoriesAsync(3);

        var batch = await Sorting.TakeAsync(World.Alpha, limit, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch.Issues.Select(issue => issue.Key), Is.EqualTo(keys.Take(handed)), "issues");
            Assert.That(batch.Remaining, Is.EqualTo(remaining), "remaining");
        });
    }

    [TestCase(0)]
    [TestCase(21)]
    [Category("AC17"), Category("TP-066")]
    public async Task Should_Answer400AndCountNoAttempt_When_TheLimitIsOutsideOneToTwenty(int limit)
    {
        var key = await Flow.WaitingStoryAsync();

        var refused = await Sorting.TakeRawAsync(World.Alpha, limit, Cancellation);

        var problem = ApiClient.Deserialize<Problem>(refused);
        await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        var third = await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(problem.Status, Is.EqualTo(400), "problem status");
            Assert.That(third.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { key }), "three attempts were left");
        });
    }

    [Test, Category("AC17"), Category("TP-073")]
    public async Task Should_StopWaiting_When_ThreeRunsTookTheIssueAndAnsweredNothing()
    {
        var key = await Flow.WaitingStoryAsync();

        var first = await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        var second = await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        var third = await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        var fourth = await Sorting.TakeAsync(World.Alpha, null, Cancellation);

        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { first, second, third }.Select(batch => batch.Issues.Count), Is.EqualTo(new[] { 1, 1, 1 }), "three hand-outs");
            Assert.That(fourth.Issues, Is.Empty, "fourth");
            Assert.That(fourth.Remaining, Is.Zero, "remaining");
            Assert.That(issue.SortingPending, Is.False, "sortingPending");
        });
    }

    [Test, Category("AC17"), Category("TP-074")]
    public async Task Should_HandTheIssueOutAgain_When_SortUnsortedFollowsThreeAttempts()
    {
        var key = await Flow.WaitingStoryAsync();
        await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        await Sorting.TakeAsync(World.Alpha, null, Cancellation);

        await Sorting.RequestAsync(World.Alpha, Cancellation);
        var again = await Sorting.TakeAsync(World.Alpha, null, Cancellation);

        Assert.That(again.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { key }));
    }

    [Test, Category("AC20"), Category("TP-038")]
    public async Task Should_HandOutOnlyItsOwnProjectsIssuesAndLists_When_OtherProjectsWaitToo()
    {
        var alphaKey = await Flow.WaitingStoryAsync();
        var betaKey = await Flow.WaitingStoryAsync("Mobile crash", 1, World.Beta);
        await Sorting.ApplyAsync(World.Beta, [ApplyAnswers.Answer(betaKey, area: "Push")], Cancellation);
        await Probe.WaitingAsync(betaKey, 1, Cancellation);

        var batch = await Sorting.TakeAsync(World.Alpha, null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { alphaKey }), "issues");
            Assert.That(batch.Areas, Is.EquivalentTo(new[] { "Payments", "Checkout" }), "areas");
            Assert.That(batch.ProposedAreas, Is.Empty, "proposals");
            Assert.That(batch.Audiences, Is.EquivalentTo(new[] { "Customer facing", "Operator facing", "Internal" }), "audiences");
            Assert.That(batch.Stacks, Is.EquivalentTo(new[] { "Main", "Web", "API" }), "stacks");
            Assert.That(batch.Remaining, Is.Zero, "remaining");
        });
    }

    [Test, Category("AC20"), Category("TP-037")]
    public async Task Should_SkipAsNotFoundAndWriteNothing_When_AnAnswerNamesAnotherProjectsIssue()
    {
        var betaKey = await Flow.WaitingStoryAsync("Mobile crash", 0, World.Beta);

        var outcome = await Sorting.ApplyAsync(
            World.Alpha, [ApplyAnswers.Answer(betaKey, area: "Payments", summary: "Written from Alpha")], Cancellation);

        var issue = await ReadAsync(betaKey);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.Results.Single().Set, Is.Empty, "set");
            Assert.That(outcome.Results.Single().Skipped.Select(skip => skip.Reason), Is.EqualTo(new[] { SortingSkipReason.NotFound }));
            Assert.That(issue.Summary, Is.Null, "summary");
            Assert.That(issue.ProposedArea, Is.Null, "proposedArea");
            Assert.That(issue.SortingPending, Is.True, "still waiting");
        });
    }

    [Test, Category("AC20"), Category("TP-037")]
    public async Task Should_Answer404_When_TakingOrApplyingInAnotherCompanysProject()
    {
        var take = await Sorting.TakeRawAsync(World.UmbraProject, null, Cancellation);
        var apply = await Sorting.ApplyRawAsync(World.UmbraProject, [ApplyAnswers.Answer("UMB-1", summary: "x")], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(take.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), take.Content);
            Assert.That(apply.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), apply.Content);
        });
    }

    [TestCase(3999, 3999)]
    [TestCase(4000, 4000)]
    [TestCase(4001, 4000)]
    [Category("AC20"), Category("TP-070")]
    public async Task Should_CutTheDescriptionAt4000Characters_When_ABatchCarriesIt(int written, int handed)
    {
        var key = await Flow.IssueAsync(
            "Story", World.Alpha, new CaseBody().With("title", "Long").With("description", new string('x', written)));
        await Probe.WaitingAsync(key, 0, Cancellation);

        var batch = await Sorting.TakeAsync(World.Alpha, null, Cancellation);

        Assert.That(batch.Issues.Single().Description, Has.Length.EqualTo(handed));
    }

    [Test, Category("AC20"), Category("TP-076")]
    public async Task Should_HandOutTheContextAndTheCurrentValues_When_AnIssueIsTaken()
    {
        var epic = await Flow.IssueAsync("Epic", World.Alpha, new CaseBody().With("title", "Checkout rework"));
        var key = await Flow.IssueAsync(
            "Story",
            World.Alpha,
            new CaseBody()
                .With("title", "Refunds fail for partial amounts")
                .With("description", "An operator cannot refund part of an order.")
                .With("acceptanceCriteria", new[] { "A part refund succeeds" })
                .With("parentKey", epic));
        var assistant = await Flow.AssistantOfAsync(World.Mila);
        await Flow.SetAsync(key, World.Mila.Token, new CaseBody().With("areaId", World.Payments));
        await Flow.SetAsync(key, assistant.Token, new CaseBody().With("summary", "Old line"));
        await Probe.DeliveringPullRequestAsync(key, "Allow part refunds", Cancellation);
        await Probe.NothingWaitsAsync(Cancellation);
        await Probe.WaitingAsync(key, 0, Cancellation);

        var issue = (await Sorting.TakeAsync(World.Alpha, null, Cancellation)).Issues.Single();

        Assert.Multiple(() =>
        {
            Assert.That(issue.Key, Is.EqualTo(key), "key");
            Assert.That(issue.Revision, Is.Not.Empty, "revision");
            Assert.That(issue.Type, Is.EqualTo("Story"), "type");
            Assert.That(issue.Title, Is.EqualTo("Refunds fail for partial amounts"), "title");
            Assert.That(issue.Description, Is.EqualTo("An operator cannot refund part of an order."), "description");
            Assert.That(issue.AcceptanceCriteria, Is.EqualTo(new[] { "A part refund succeeds" }), "criteria");
            Assert.That(issue.ParentTitle, Is.EqualTo("Checkout rework"), "parentTitle");
            Assert.That(issue.PullRequestTitles, Is.EqualTo(new[] { "Allow part refunds" }), "pullRequestTitles");
            Assert.That(
                issue.Fillable,
                Is.EquivalentTo(new[] { SortingField.AUDIENCE, SortingField.STACK, SortingField.SUMMARY }),
                "fillable");
            Assert.That(issue.Area, Is.EqualTo("Payments"), "area");
            Assert.That(issue.Summary, Is.EqualTo("Old line"), "summary");
        });
    }

    [TestCase("take")]
    [TestCase("apply")]
    [TestCase("request")]
    [TestCase("proposals")]
    [TestCase("accept")]
    [TestCase("dismiss")]
    [Category("AC20")]
    public async Task Should_Answer401_When_NoTokenIsSent(string operation)
    {
        var anonymous = new ApplyClient(Api, string.Empty);

        var response = await (operation switch
        {
            "take" => anonymous.TakeRawAsync(World.Alpha, null, Cancellation),
            "apply" => anonymous.ApplyRawAsync(World.Alpha, [ApplyAnswers.Answer("ALP-1")], Cancellation),
            "request" => anonymous.RequestRawAsync(World.Alpha, Cancellation),
            "proposals" => anonymous.ProposalsRawAsync(World.Alpha, Cancellation),
            "accept" => anonymous.AcceptRawAsync(World.Alpha, new CaseBody().With("name", "Refunds"), Cancellation),
            _ => anonymous.DismissRawAsync(World.Alpha, "Refunds", Cancellation),
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
    }
}
