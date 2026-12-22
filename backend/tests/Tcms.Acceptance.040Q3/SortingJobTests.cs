using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.PullRequests;
using Tcms.IntegrationTests.Harness;
using SourceProject = Tcms.Tracker.Imports.SourceProject;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>Plan 040 AC1, AC2, AC3 (API half), AC4 (nothing enqueued), AC17 (further runs) and AC20 (the job's one tool).</summary>
[TestFixture]
public sealed class SortingJobTests : JobSortingTest
{
    private const string JobTitle = "Sort new and changed issues";

    [Test, Category("AC1"), Category("TP-004")]
    public async Task Should_SortANewIssueWithNothingTyped_When_TheServerAgentRunsTheJob()
    {
        await SaveAgentAsync(World.Alpha);
        await AreaAsync("Payments");
        var filed = await FileAsync("Refunds are slow");
        await DrainAsync();
        var queued = await SortJobsAsync();
        var run = await ClaimSortingAsync();
        var model = new JobSortingClient(Ai, run.Credential.Token);
        var batch = await model.TakeAsync(World.Alpha, 20, Cancellation);

        await model.ApplyAsync(World.Alpha, Answers(batch, stack: "Main"), Cancellation);
        await ReportAsync(run.LeaseId, Result("DONE"));
        await DrainAsync();

        var issue = await ReadAsync(filed.Key);
        var row = await Rows.JobAsync(run.JobId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(queued, Has.Count.EqualTo(1));
            Assert.That(queued[0].Title, Is.EqualTo(JobTitle));
            Assert.That(queued[0].RequestedBy, Is.Null);
            Assert.That(row["unattended"], Is.True);
            Assert.That(batch.Stacks, Is.EqualTo(new[] { "Main" }));
            Assert.That(issue.Area?.Name, Is.EqualTo("Payments"));
            Assert.That(issue.Audience?.Name, Is.EqualTo("Operator facing"));
            Assert.That(issue.Stack?.Name, Is.EqualTo("Main"));
            Assert.That(issue.Summary, Is.EqualTo($"A customer notices {filed.Key}."));
            Assert.That(
                issue.Suggested,
                Is.EquivalentTo(new[] { SortingField.AREA, SortingField.AUDIENCE, SortingField.STACK, SortingField.SUMMARY }));
            Assert.That(issue.SortingPending, Is.False);
        });
    }

    [Test, Category("AC1"), Category("TP-005")]
    public async Task Should_ProposeAnAreaAndSetNoStack_When_NoAreaFitsAndTheProjectHasNoStacks()
    {
        await SaveAgentAsync(World.Alpha);
        await AreaAsync("Payments");
        var main = await new StackProbe(Suite.OwnerConnectionString).StackIdAsync(World.Company, World.Alpha, "Main", Cancellation);
        await Ai.Stacks(await SessionAsync(World.Mara)).ArchiveAsync(main, HttpStatusCode.OK, Cancellation);
        var filed = await FileAsync("Warehouse labels print blank");
        await DrainAsync();
        var run = await ClaimSortingAsync();
        var model = new JobSortingClient(Ai, run.Credential.Token);
        var batch = await model.TakeAsync(World.Alpha, 20, Cancellation);

        await model.ApplyAsync(World.Alpha, Answers(batch, area: "Labels", audience: "Internal"), Cancellation);
        await ReportAsync(run.LeaseId, Result("DONE"));
        await DrainAsync();

        var issue = await ReadAsync(filed.Key);
        Assert.Multiple(() =>
        {
            Assert.That(batch.Stacks, Is.Empty);
            Assert.That(batch.Areas, Is.EqualTo(new[] { "Payments" }));
            Assert.That(issue.ProposedArea, Is.EqualTo("Labels"));
            Assert.That(issue.Area, Is.Null);
            Assert.That(issue.Audience?.Name, Is.EqualTo("Internal"));
            Assert.That(issue.Stack, Is.Null);
            Assert.That(issue.Summary, Is.EqualTo($"A customer notices {filed.Key}."));
            Assert.That(issue.Suggested, Is.EquivalentTo(new[] { SortingField.AUDIENCE, SortingField.SUMMARY }));
        });
    }

    [Test, Category("AC2"), Category("TP-050")]
    public async Task Should_QueueTheNewIssue_When_OneIsCreatedAfterTheLastRun()
    {
        await SortedIssueAsync();

        var filed = await FileAsync("Exports time out");
        await DrainAsync();

        await AssertQueuedAsync(filed.Key);
    }

    [Category("AC2"), Category("TP-050")]
    [TestCase("title")]
    [TestCase("description")]
    [TestCase("acceptance criteria")]
    public async Task Should_QueueTheIssueAgain_When_ItsTextChanges(string change)
    {
        var sorted = await SortedIssueAsync();
        var edit = change switch
        {
            "title" => new CaseBody().With("title", "Refunds are very slow"),
            "description" => new CaseBody().With("description", "A refund takes a day to show."),
            "acceptance criteria" => new CaseBody().With(
                "acceptanceCriteria", new[] { new CaseBody().With("text", "A refund shows within a minute").With("done", false) }),
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, "No such change."),
        };

        await EditAsync(sorted.Key, edit);
        await DrainAsync();

        await AssertQueuedAsync(sorted.Key);
    }

    [Test, Category("AC2"), Category("TP-051")]
    public async Task Should_QueueTheIssueAgain_When_ItsParentChanges()
    {
        var sorted = await SortedIssueAsync();
        var epic = await FileAsync("Payments epic", "Epic");
        await DrainAsync();
        await RunAsync(await ClaimSortingAsync());
        await AssertSortedAsync(epic.Key);

        await EditAsync(sorted.Key, new CaseBody().With("parentKey", epic.Key));
        await DrainAsync();

        await AssertQueuedAsync(sorted.Key);
    }

    [Test, Category("AC2"), Category("TP-052")]
    public async Task Should_QueueTheIssueAgain_When_ItsDeliveringPullRequestMerges()
    {
        var sorted = await SortedIssueAsync();
        var hook = await ConnectRepositoryAsync();
        var title = $"{sorted.Key} Speed up refunds";
        await DeliverAsync(hook, hook.Opened(1, title, 0));
        var openBeforeTheMerge = Open(await SortJobsAsync());

        await DeliverAsync(hook, hook.Merged(1, title, 1));

        Assert.That(openBeforeTheMerge, Is.Empty, "opening a pull request queued a sort");
        await AssertQueuedAsync(sorted.Key);
    }

    [Category("AC2"), Category("TP-053")]
    [TestCase("status move")]
    [TestCase("comment")]
    [TestCase("rank")]
    [TestCase("label")]
    public async Task Should_QueueNothing_When_TheChangeIsNotOneThatReSorts(string change)
    {
        var sorted = await SortedIssueAsync();
        var other = await FileAsync("Exports time out");
        await DrainAsync();
        await RunAsync(await ClaimSortingAsync());
        await AssertSortedAsync(other.Key);
        var before = await SortJobsAsync();
        var member = await MemberAsync();

        switch (change)
        {
            case "status move":
                await MoveAsync(sorted.Key);
                break;
            case "comment":
                await Ai.Issues(member).CommentAsync(sorted.Key, "Seen again today.", Cancellation);
                break;
            case "rank":
                Expect(await Ai.Issues(member).RankBeforeRawAsync(other.Key, sorted.Key, Cancellation), HttpStatusCode.OK);
                break;
            case "label":
                var label = await new JobSortingClient(Ai, await SessionAsync(World.Mara))
                    .CreateLabelAsync(World.Alpha, "urgent", Cancellation);
                await new JobSortingClient(Ai, member).PutLabelsAsync(sorted.Key, label.Id, Cancellation);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change), change, "No such change.");
        }

        await DrainAsync();

        var issue = await ReadAsync(sorted.Key);
        var after = await SortJobsAsync();
        Assert.Multiple(() =>
        {
            Assert.That(issue.SortingPending, Is.False);
            Assert.That(after.Select(job => job.Id), Is.EquivalentTo(before.Select(job => job.Id)));
        });
    }

    [Test, Category("AC2"), Category("TP-054")]
    public async Task Should_QueueNothing_When_IssuesAreImported()
    {
        var sorted = await SortedIssueAsync();
        var before = await SortJobsAsync();
        Source.Holding(new SourceProject("PROJ", "Northwind Storefront", 3), SourceSnapshots.Of("PROJ", 3));
        var imports = Ai.Imports(await SessionAsync(World.Mara));

        await new ImportFlow(imports, Cancellation).CompletedAsync(
            ImportRequests.Run(World.Alpha, sorted.Status.Id, ImportRequests.Defaults()));
        await DrainAsync();

        var after = await SortJobsAsync();
        var first = await ReadAsync("PROJ-1");
        var last = await ReadAsync("PROJ-3");
        Assert.Multiple(() =>
        {
            Assert.That(first.SortingPending, Is.False);
            Assert.That(last.SortingPending, Is.False);
            Assert.That(after.Select(job => job.Id), Is.EquivalentTo(before.Select(job => job.Id)));
        });
    }

    [Test, Category("AC2"), Category("AC17"), Category("TP-055")]
    public async Task Should_KeepOneOpenJobAndAddOneAfterIt_Only_WhileIssuesStillWait()
    {
        await SaveAgentAsync(World.Alpha);
        await AreaAsync("Payments");
        var filed = new[] { await FileAsync("First"), await FileAsync("Second"), await FileAsync("Third") };
        await DrainAsync();
        var whenFiled = await SortJobsAsync();
        foreach (var issue in filed)
        {
            await EditAsync(issue.Key, new CaseBody().With("title", $"{issue.Title} again"));
        }

        await DrainAsync();
        var whenEdited = await SortJobsAsync();

        await RunAsync(await ClaimSortingAsync(), limit: 1);
        var afterOneAnswered = await SortJobsAsync();
        await RunAsync(await ClaimSortingAsync());
        var afterAllAnswered = await SortJobsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(whenFiled, Has.Count.EqualTo(1));
            Assert.That(whenEdited.Select(job => job.Id), Is.EquivalentTo(whenFiled.Select(job => job.Id)));
            Assert.That(afterOneAnswered, Has.Count.EqualTo(2));
            Assert.That(Open(afterOneAnswered), Has.Count.EqualTo(1));
            Assert.That(afterAllAnswered, Has.Count.EqualTo(2));
            Assert.That(Open(afterAllAnswered), Is.Empty);
        });
    }

    [Category("AC2"), Category("TP-056")]
    [TestCase("FAILED")]
    [TestCase("CANCELLED")]
    public async Task Should_QueueNoFurtherJobUntilAChange_When_ARunEnds(string outcome)
    {
        await SaveAgentAsync(World.Alpha);
        var filed = await FileAsync("Refunds are slow");
        await DrainAsync();
        var queued = await SortJobsAsync();
        Assert.That(queued, Has.Count.EqualTo(1));
        if (outcome == "FAILED")
        {
            var run = await ClaimSortingAsync();
            await ReportAsync(run.LeaseId, Result("FAILED", errorCode: "run-limit"));
        }
        else
        {
            var cancelled = await Ai.AiJobs(await SessionAsync(World.Mara)).CancelRawAsync(World.Alpha, queued[0].Id, Cancellation);
            Expect(cancelled, HttpStatusCode.OK);
        }

        await DrainAsync();
        var ended = await SortJobsAsync();
        var waiting = await ReadAsync(filed.Key);

        await EditAsync(filed.Key, new CaseBody().With("title", "Refunds are very slow"));
        await DrainAsync();

        var changed = await SortJobsAsync();
        Assert.Multiple(() =>
        {
            Assert.That(ended.Select(job => job.Id), Is.EqualTo(new[] { queued[0].Id }));
            Assert.That(Open(ended), Is.Empty);
            Assert.That(waiting.SortingPending, Is.True);
            Assert.That(changed, Has.Count.EqualTo(2));
            Assert.That(Open(changed), Has.Count.EqualTo(1));
        });
    }

    [Test, Category("AC3"), Category("TP-006")]
    public async Task Should_ListOneWaitingJobAndSortOnTheMembersRun_When_ThereIsNoServerAgent()
    {
        await AreaAsync("Payments");
        var filed = new[] { await FileAsync("First"), await FileAsync("Second"), await FileAsync("Third") };
        await DrainAsync();
        var waiting = await SortJobsAsync();
        var serverClaim = await GatewayClaimRawAsync();
        Assert.That(waiting, Has.Count.EqualTo(1));

        var claim = await Ai.AiJobs(await MemberAsync()).ClaimRawAsync(World.Alpha, waiting[0].Id, Cancellation);
        Expect(claim, HttpStatusCode.OK);
        var batch = await RunAsync(ApiClient.Deserialize<AiJobRun>(claim));

        var done = await ReadJobAsync(World.Alpha, waiting[0].Id);
        var after = await SortJobsAsync();
        var sorted = new List<Issue>();
        foreach (var issue in filed)
        {
            sorted.Add(await ReadAsync(issue.Key));
        }

        Assert.Multiple(() =>
        {
            Assert.That(waiting[0].State, Is.EqualTo(AiJobState.WAITING));
            Assert.That(waiting[0].WaitingReason, Is.EqualTo(AiJobWaitingReason.NO_SERVER_AGENT));
            Assert.That(waiting[0].Title, Is.EqualTo(JobTitle));
            Assert.That(waiting[0].Payer, Is.Null);
            Assert.That(serverClaim.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(batch.Issues.Select(issue => issue.Key), Is.EquivalentTo(filed.Select(issue => issue.Key)));
            Assert.That(done.State, Is.EqualTo(AiJobState.DONE));
            Assert.That(done.Payer, Is.EqualTo(AiJobPayer.PERSON));
            Assert.That(done.PaidBy?.Id, Is.EqualTo(World.Milo));
            Assert.That(sorted.Select(issue => issue.SortingPending), Is.All.False);
            Assert.That(sorted.Select(issue => issue.Area?.Name), Is.All.EqualTo("Payments"));
            Assert.That(after, Has.Count.EqualTo(1));
        });
    }

    [Test, Category("AC4"), Category("TP-057")]
    public async Task Should_EnqueueNoJob_When_AiIsOff()
    {
        var session = await IssuedSessionAsync(World.Milo, World.Company);
        var issues = Api.Issues(session);
        var typeId = await issues.TypeIdAsync(World.Alpha, "Task", Cancellation);

        var filed = await issues.CreateAsync(IssueBodies.New(World.Alpha, typeId, "Refunds are slow"), Cancellation);
        await issues.UpdateAsync(filed.Key, new CaseBody().With("title", "Refunds are very slow"), Cancellation);
        await OutboxDrain.CompanyAsync(World.Company, Cancellation);
        var requested = await new JobSortingClient(Api, session).RequestRawAsync(World.Alpha, Cancellation);
        await OutboxDrain.CompanyAsync(World.Company, Cancellation);

        var issue = await issues.GetAsync(filed.Key, Cancellation);
        var jobs = await Rows.CountAsync(
            "SELECT count(*) FROM ai_job WHERE project_id = @project", Cancellation, ("project", World.Alpha));
        Assert.Multiple(() =>
        {
            Assert.That(requested.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), requested.Content);
            Assert.That(issue.SortingPending, Is.True, "the request is recorded with AI off; only the job is not enqueued");
            Assert.That(jobs, Is.Zero);
        });
    }

    [Test, Category("AC17"), Category("TP-067")]
    public async Task Should_SortEveryIssueByFurtherRuns_When_MoreThanTwentyWait()
    {
        await SaveAgentAsync(World.Alpha);
        await AreaAsync("Payments");
        var filed = new List<string>();
        foreach (var number in Enumerable.Range(1, 45))
        {
            filed.Add((await FileAsync($"Issue {number}")).Key);
        }

        await DrainAsync();

        var taken = new List<IReadOnlyList<string>>();
        var openBeforeEachRun = new List<int>();
        var open = Open(await SortJobsAsync());
        while (open.Count > 0 && taken.Count < 4)
        {
            openBeforeEachRun.Add(open.Count);
            taken.Add((await RunAsync(await ClaimSortingAsync())).Issues.Select(issue => issue.Key).ToList());
            open = Open(await SortJobsAsync());
        }

        var jobs = await SortJobsAsync();
        var last = await ReadAsync(filed[^1]);
        Assert.Multiple(() =>
        {
            Assert.That(taken.Select(batch => batch.Count), Is.EqualTo(new[] { 20, 20, 5 }));
            Assert.That(taken.SelectMany(batch => batch), Is.EquivalentTo(filed));
            Assert.That(openBeforeEachRun, Is.EqualTo(new[] { 1, 1, 1 }));
            Assert.That(jobs, Has.Count.EqualTo(3));
            Assert.That(open, Is.Empty);
            Assert.That(last.SortingPending, Is.False);
        });
    }

    [Test, Category("AC20"), Category("TP-071")]
    public async Task Should_AllowOnlyTheSortingTool_When_ASortingJobIsClaimed()
    {
        await SaveAgentAsync(World.Alpha);
        await FileAsync("Refunds are slow");
        await DrainAsync();

        var run = await ClaimSortingAsync();

        Assert.That(run.Tools, Is.EqualTo(new[] { "tcms_write_sorting" }));
    }

    /// <summary>The issue waits again and one sorting job is open for it.</summary>
    private async Task AssertQueuedAsync(string key)
    {
        var issue = await ReadAsync(key);
        var open = Open(await SortJobsAsync());
        Assert.Multiple(() =>
        {
            Assert.That(issue.SortingPending, Is.True, $"{key} does not wait");
            Assert.That(open, Has.Count.EqualTo(1));
        });
    }

    /// <summary>A repository of Alpha, connected to GitHub by its Manager on the AI host.</summary>
    private async Task<Hook> ConnectRepositoryAsync()
    {
        const string fullName = "acme/alpha";
        var manager = await SessionAsync(World.Mara);
        var repository = await Seed.RepositoryRowAsync(World.Company, World.Alpha, "alpha", null, Cancellation);
        var shown = await new GithubConnectionClient(Ai, manager).ConnectAsync(
            World.Alpha, repository, HttpStatusCode.Created, Cancellation);
        var path = new Uri(shown.Connection.HookUrl).AbsolutePath;
        return new Hook(
            Guid.Parse(path.Split('/')[^1]), repository, World.Alpha, World.Company, path, shown.Secret, fullName, manager);
    }

    /// <summary>One signed delivery, accepted, then delivered through the outbox.</summary>
    private async Task DeliverAsync(Hook hook, PullRequestPayload payload)
    {
        var body = payload.ToJson();
        RestResponse response = await new GithubDeliveryClient(Ai).PostRawAsync(
            hook.Path, "pull_request", body, DeliverySignature.Of(hook.Secret, body), "application/json", Cancellation);
        Expect(response, HttpStatusCode.Accepted);
        await DrainAsync();
    }
}
