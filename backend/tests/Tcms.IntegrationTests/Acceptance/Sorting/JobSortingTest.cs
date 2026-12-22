using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;
using Tcms.Tracker.Imports;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// The base of the plan 040 job tests: plan 039's <see cref="AssistTest"/> (a host with AI on, Acme's Alpha) with its
/// outbox run by hand, an import source that reaches nothing, and the model played by <c>take</c> and <c>apply</c> under the
/// credential the claim hands out. No vendor is called.
/// </summary>
public abstract class JobSortingTest : AssistTest
{
    protected const string SortKind = "issues.sort";

    private const int MostPasses = 10;

    protected FakeImportSource Source { get; } = new();

    protected override void Customize(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IImportSource>();
            services.AddSingleton<IImportSource>(Source);
        });

    [SetUp]
    public void ResetTheSource() => Source.Reset();

    /// <summary>
    /// Delivers Acme's due outbox rows on the AI host until a pass delivers none: the host's fake clock never fires the
    /// dispatcher, and one delivery may record the next event.
    /// </summary>
    protected async Task DrainAsync()
    {
        var delivered = 0;
        var passes = 0;
        do
        {
            await using var scope = Host.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(World.Company);
            delivered = await OutboxBinding.DispatchDueAsync(scope.ServiceProvider, Cancellation);
            passes++;
        }
        while (delivered > 0 && passes < MostPasses);
    }

    protected Task<string> MemberAsync() => SessionAsync(World.Milo);

    /// <summary>A live area of Alpha's flat Area list.</summary>
    protected Task<Guid> AreaAsync(string name) =>
        Seed.FeatureValueAsync(
            World.Company, World.Alpha, null, name, name.ToLowerInvariant(), null, 0, false, Cancellation);

    /// <summary>A body for a new Alpha issue of <paramref name="typeName"/>.</summary>
    protected async Task<CaseBody> BodyAsync(string title, string typeName = "Task")
    {
        var typeId = await Ai.Issues(await MemberAsync()).TypeIdAsync(World.Alpha, typeName, Cancellation);
        return IssueBodies.New(World.Alpha, typeId, title).With("description", $"{title}: what a customer sees.");
    }

    /// <summary>Alpha's Member files an issue; nothing is delivered yet.</summary>
    protected async Task<Issue> FileAsync(string title, string typeName = "Task") =>
        await Ai.Issues(await MemberAsync()).CreateAsync(await BodyAsync(title, typeName), Cancellation);

    protected async Task<Issue> ReadAsync(string key) => await Ai.Issues(await MemberAsync()).GetAsync(key, Cancellation);

    protected async Task<Issue> EditAsync(string key, CaseBody body) =>
        await Ai.Issues(await MemberAsync()).UpdateAsync(key, body, Cancellation);

    /// <summary>Alpha's sorting jobs, whatever their state.</summary>
    protected async Task<IReadOnlyList<AiJob>> SortJobsAsync()
    {
        var page = await Ai.AiJobs(await MemberAsync()).ListAsync(World.Alpha, Cancellation);
        return page.Items.Where(job => job.Kind == SortKind).ToList();
    }

    protected static IReadOnlyList<AiJob> Open(IEnumerable<AiJob> jobs) =>
        jobs.Where(job => job.State is AiJobState.QUEUED or AiJobState.WAITING or AiJobState.RUNNING).ToList();

    /// <summary>The server agent's claim, which must be a sorting job.</summary>
    protected async Task<AiJobClaimed> ClaimSortingAsync()
    {
        var claimed = await ClaimAsync();
        Assert.That(claimed.Kind, Is.EqualTo(SortKind));
        return claimed;
    }

    /// <summary>One answer per issue of the batch: the given names, under the revision the batch carried.</summary>
    protected static IReadOnlyList<CaseBody> Answers(
        SortingBatch batch, string area = "Payments", string audience = "Operator facing", string? stack = null)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return batch.Issues
            .Select(issue =>
            {
                var answer = new CaseBody()
                    .With("key", issue.Key)
                    .With("revision", issue.Revision)
                    .With("area", area)
                    .With("audience", audience)
                    .With("summary", $"A customer notices {issue.Key}.");
                return stack is null ? answer : answer.With("stack", stack);
            })
            .ToList();
    }

    /// <summary>A whole run under <paramref name="run"/>: take, answer every issue, end it <c>DONE</c>, deliver what that raises.</summary>
    protected async Task<SortingBatch> RunAsync(AiJobRun run, int limit = 20)
    {
        ArgumentNullException.ThrowIfNull(run);
        var model = new JobSortingClient(Ai, run.Credential.Token);
        var batch = await model.TakeAsync(World.Alpha, limit, Cancellation);
        Assert.That(batch.Issues, Is.Not.Empty, "a sorting run was handed no issue");
        await model.ApplyAsync(World.Alpha, Answers(batch), Cancellation);
        await ReportAsync(run.LeaseId, Result("DONE"));
        await DrainAsync();
        return batch;
    }

    /// <summary>
    /// The baseline of a re-sort test: a server agent, the area <c>Payments</c>, and one issue filed, sorted by one finished
    /// run and no longer waiting.
    /// </summary>
    protected async Task<Issue> SortedIssueAsync(string title = "Refunds are slow", string typeName = "Task")
    {
        await SaveAgentAsync(World.Alpha);
        await AreaAsync("Payments");
        var issue = await FileAsync(title, typeName);
        await DrainAsync();
        await RunAsync(await ClaimSortingAsync());
        await AssertSortedAsync(issue.Key);
        return issue;
    }

    /// <summary>The issue waits no more and no sorting job is open.</summary>
    protected async Task AssertSortedAsync(string key)
    {
        var issue = await ReadAsync(key);
        var open = Open(await SortJobsAsync());
        Assert.Multiple(() =>
        {
            Assert.That(issue.SortingPending, Is.False, $"{key} still waits");
            Assert.That(issue.Summary, Is.EqualTo($"A customer notices {key}."));
            Assert.That(open, Is.Empty);
        });
    }

    /// <summary>A transition the issue's workflow allows, as the Member.</summary>
    protected async Task MoveAsync(string key)
    {
        var issue = await ReadAsync(key);
        var response = await Ai.Issues(await MemberAsync()).TransitionRawAsync(key, issue.AllowedTransitions[0].Id, Cancellation);
        Expect(response, HttpStatusCode.OK);
    }
}
