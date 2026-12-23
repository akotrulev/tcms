using System.Globalization;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.PullRequests;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The base of Q3's tests (plan 044): plan 039's <see cref="AssistTest"/> (a host with AI on, Acme's Alpha) with the open release of Alpha's
/// seeded <c>Main</c> stack, the areas <c>Payments</c> and <c>Accounts</c> and its outbox run by hand. <c>Mara</c> files, cuts and closes,
/// <c>Milo</c> tests and asks. No vendor is called: a run's reads and writes are made with the credential its claim hands out.
/// </summary>
public abstract class PackWriteTest : AssistTest
{
    protected const string JobKind = "pack.write";

    private const int MostPasses = 10;
    private const int MostRuns = 10;

    private StackIds? main;

    protected StackIds Main => main ?? throw new InvalidOperationException("The release is not read; SeedTheOpenReleaseAsync has not run.");

    protected Guid Release => Main.Release;

    protected Guid Payments { get; private set; }

    protected Guid Accounts { get; private set; }

    [SetUp]
    public async Task SeedTheOpenReleaseAsync()
    {
        var stacks = new StackProbe(Suite.OwnerConnectionString);
        var stack = await stacks.StackIdAsync(World.Company, World.Alpha, "Main", Cancellation);
        main = new StackIds(stack, await stacks.OpenReleaseIdAsync(World.Company, stack, Cancellation));
        Payments = await AreaAsync("Payments", "payments", 0);
        Accounts = await AreaAsync("Accounts", "accounts", 1);
    }

    // ---- who asks ----

    protected async Task<PackWriteClient> MemberPacksAsync() => new(Ai, await SessionAsync(World.Milo));

    /// <summary>A new assistant of the Member's: an API token, so what it writes is not held.</summary>
    protected async Task<PackWriteClient> AssistantPacksAsync() => new(Ai, (await AssistantAsync(World.Milo, World.Alpha)).Secret);

    // ---- the release ----

    /// <summary>A further stack of Alpha with its open release.</summary>
    protected async Task<StackIds> PackWriteStackAsync(string name, string version)
    {
        var stack = await Seed.StackRowAsync(World.Company, World.Alpha, name, 1, null, Cancellation);
        return new StackIds(stack, await Seed.OpenReleaseRowAsync(World.Company, World.Alpha, stack, version, null, Cancellation));
    }

    /// <summary>A Done task in <paramref name="stack"/>'s open release, <c>Main</c>'s unless another is named; no area is "No area".</summary>
    protected async Task<string> PackWriteDoneAsync(string title, Guid? area = null, StackIds? stack = null) =>
        await DoneTaskAsync(Ai, await SessionAsync(World.Mara), stack ?? Main, title, area, Now);

    /// <summary>A release area holds at most <paramref name="limit"/> issues from the next cut on.</summary>
    protected async Task PackWriteSplitAsync(int limit)
    {
        var projects = Ai.Projects(await SessionAsync(World.Mara));
        Expect(
            await projects.SaveSettingsRawAsync(World.Alpha, CutBodies.SettingsWithLimit(limit), Cancellation), HttpStatusCode.OK);
    }

    /// <summary>The Manager cuts the release through <c>cutRelease</c> on the AI host, and what that raises is delivered.</summary>
    protected async Task PackWriteCutAsync(Guid releaseId)
    {
        await CutAsync(Ai, await SessionAsync(World.Mara), releaseId);
        await PackWriteDrainAsync();
    }

    /// <summary>
    /// Files these Done tasks and cuts <c>Main</c>'s release on the run's host, where AI is off, delivering its events there: a release
    /// cut before the feature.
    /// </summary>
    protected async Task PackWriteCutWithAiOffAsync(params (string Title, Guid Area)[] issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var session = await IssuedSessionAsync(World.Mara, World.Company);
        foreach (var (title, area) in issues)
        {
            await DoneTaskAsync(Api, session, Main, title, area, TargetNow);
        }

        await CutAsync(Api, session, Release);
        await OutboxDrain.CompanyAsync(World.Company, Cancellation);
    }

    /// <summary>The Manager marks <c>Main</c>'s cut release in production, records a passed smoke test and closes it.</summary>
    protected async Task PackWriteCloseAsync(params string[] unpassedKeys)
    {
        var steps = new StepClient(Ai, await SessionAsync(World.Mara));
        await steps.MarkAsync(Release, StepBodies.Step(unpassedKeys), Cancellation);
        await steps.SmokeAsync(Release, StepBodies.Smoke("PASS"), Cancellation);
        await steps.CloseAsync(Release, StepBodies.Step(unpassedKeys), Cancellation);
        await PackWriteDrainAsync();
    }

    /// <summary>
    /// The Member records the issue of <c>Main</c>'s release Failed and then moves it back to Done, a minute passing on the host's clock
    /// before each, so that what was written earlier reads as written before the fix.
    /// </summary>
    protected async Task PackWriteFailAndFixAsync(string key, string note)
    {
        Host.Time.Advance(TimeSpan.FromMinutes(1));
        await new VerdictClient(Ai, await SessionAsync(World.Milo)).RecordAsync(Release, key, VerdictBodies.Failed(note), Cancellation);
        Host.Time.Advance(TimeSpan.FromMinutes(1));
        var session = await SessionAsync(World.Milo);
        var workflow = await Ai.Workflows(session).GetAsync(World.Alpha, Cancellation);
        var done = workflow.Statuses.Single(status => status.Role == IssueStatusRole.DONE).Id;
        await Ai.Issues(session).TransitionAsync(key, done, Cancellation);
        await PackWriteDrainAsync();
    }

    /// <summary><paramref name="writer"/> saves <c>draft one</c> on each issue of <c>Main</c>'s release.</summary>
    protected async Task PackWriteDraftAsync(PackWriteClient writer, params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var key in keys)
        {
            await writer.SaveAsync(Release, key, PackWriteBodies.Entry("draft one"), Cancellation);
        }
    }

    // ---- the outbox and the jobs ----

    /// <summary>
    /// Delivers Acme's due outbox rows on the AI host until a pass delivers none, then drops every job of another kind (filing an issue
    /// queues a sorting run), so that whatever the gateway claims next is a writing job.
    /// </summary>
    protected async Task PackWriteDrainAsync()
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

        await Rows.ExecuteAsync("DELETE FROM ai_job WHERE kind <> @kind", Cancellation, ("kind", JobKind));
    }

    /// <summary>The writing jobs of a release, <c>Main</c>'s unless another is named, listed by <c>kind</c> and <c>subjectId</c>.</summary>
    protected async Task<IReadOnlyList<AiJob>> PackWriteJobsAsync(Guid? releaseId = null)
    {
        var jobs = Ai.AiJobs(await SessionAsync(World.Milo));
        var page = await jobs.ListAsync(
            World.Alpha, Cancellation, ("kind", JobKind), ("subjectId", (releaseId ?? Release).ToString("D")));
        return page.Items;
    }

    protected static IReadOnlyList<AiJob> PackWriteOpen(IEnumerable<AiJob> jobs) =>
        jobs.Where(job => job.State is AiJobState.QUEUED or AiJobState.WAITING or AiJobState.RUNNING).ToList();

    /// <summary>A job's <c>subjectKey</c>: the area id or <c>none</c>, and the part.</summary>
    protected static string PackWriteKey(Guid? area, int part) =>
        string.Create(CultureInfo.InvariantCulture, $"{area?.ToString("D") ?? "none"}:{part}");

    /// <summary>Whether each job is stored as unattended, which the contract's job does not say.</summary>
    protected async Task<IReadOnlyList<bool>> PackWriteUnattendedAsync(IReadOnlyList<AiJob> jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        var unattended = new List<bool>();
        foreach (var job in jobs)
        {
            unattended.Add((bool)(await Rows.JobAsync(job.Id, Cancellation))["unattended"]!);
        }

        return unattended;
    }

    /// <summary>The Manager cancels <c>Main</c>'s open writing jobs, so that a later request for a part is not the same job; those cancelled.</summary>
    protected async Task<IReadOnlyList<AiJob>> PackWriteCancelOpenJobsAsync()
    {
        var manager = Ai.AiJobs(await SessionAsync(World.Mara));
        var open = PackWriteOpen(await PackWriteJobsAsync());
        foreach (var job in open)
        {
            Expect(await manager.CancelRawAsync(World.Alpha, job.Id, Cancellation), HttpStatusCode.OK);
        }

        await PackWriteDrainAsync();
        return open;
    }

    /// <summary>The Member asks for writing on <c>Main</c>'s release, expecting <c>202</c>, and the request is delivered.</summary>
    protected async Task<PackWriteResult> PackWriteAskAsync(CaseBody input)
    {
        var response = await (await MemberPacksAsync()).WriteRawAsync(Release, input, Cancellation);
        Expect(response, HttpStatusCode.Accepted);
        await PackWriteDrainAsync();
        return ApiClient.Deserialize<PackWriteResult>(response);
    }

    // ---- runs ----

    /// <summary>
    /// The server agent runs every job it is offered until it is offered none: each writes the issues its material marks <c>write</c> and
    /// ends <c>DONE</c>. The claims, in the order they were handed out.
    /// </summary>
    protected async Task<IReadOnlyList<AiJobClaimed>> PackWriteRunOfferedAsync()
    {
        var runs = new List<AiJobClaimed>();
        var response = await GatewayClaimRawAsync();
        while (response.StatusCode == HttpStatusCode.OK && runs.Count < MostRuns)
        {
            var run = ApiClient.Deserialize<AiJobClaimed>(response);
            await FinishAsync(run);
            runs.Add(run);
            response = await GatewayClaimRawAsync();
        }

        Expect(response, HttpStatusCode.NoContent);
        return runs;
    }

    /// <summary>The Member claims the job and runs it on their own key; the job as it reads afterwards.</summary>
    protected async Task<AiJob> PackWriteRunAsMemberAsync(Guid jobId)
    {
        var claim = await Ai.AiJobs(await SessionAsync(World.Milo)).ClaimRawAsync(World.Alpha, jobId, Cancellation);
        Expect(claim, HttpStatusCode.OK);
        await FinishAsync(ApiClient.Deserialize<AiJobRun>(claim));
        return await ReadJobAsync(World.Alpha, jobId);
    }

    protected static void AssertProblem(RestResponse response, HttpStatusCode status, string type)
    {
        Expect(response, status);
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo(type), response.Content);
    }

    /// <summary>A whole run: read the part's material and save each <c>write</c> issue with the run's credential, then report <c>DONE</c>.</summary>
    private async Task FinishAsync(AiJobRun run)
    {
        var subject = (await PackWriteJobsAsync()).Single(job => job.Id == run.JobId).SubjectKey!.Split(':');
        Guid? area = subject[0] == "none" ? null : Guid.Parse(subject[0]);
        var writer = new PackWriteClient(Ai, run.Credential.Token);
        var material = await writer.MaterialAsync(Release, area, int.Parse(subject[1], CultureInfo.InvariantCulture), Cancellation);
        foreach (var issue in material.Issues.Where(issue => issue.Write))
        {
            await writer.SaveAsync(Release, issue.Key, PackWriteBodies.Written(issue.MaterialVersion), Cancellation);
        }

        await ReportAsync(run.LeaseId, Result("DONE"));
        await PackWriteDrainAsync();
    }

    private async Task<string> DoneTaskAsync(
        ApiClient api, string session, StackIds stack, string title, Guid? area, DateTimeOffset includedAt)
    {
        var issues = api.Issues(session);
        var type = await issues.TypeIdAsync(World.Alpha, "Task", Cancellation);
        var body = IssueBodies.New(World.Alpha, type, title);
        if (area is not null)
        {
            body.With("areaId", area);
        }

        var key = (await issues.CreateAsync(body, Cancellation)).Key;
        await Seed.PlaceIssueRowAsync(World.Company, key, stack.Stack, stack.Release, includedAt, Cancellation);
        await Seed.PutIssueInStatusAsync(World.Company, World.Alpha, key, "Done", Cancellation);
        return key;
    }

    private async Task CutAsync(ApiClient api, string session, Guid releaseId)
    {
        var cuts = new CutClient(api, session);
        var preview = await cuts.PreviewAsync(releaseId, Cancellation);
        var keys = preview.Contents.Issues.Select(issue => issue.Key).ToArray();
        await cuts.CutAsync(releaseId, CutBodies.Of(keys, [], null, null), Cancellation);
    }

    private Task<Guid> AreaAsync(string name, string path, int position) =>
        Seed.FeatureValueAsync(World.Company, World.Alpha, null, name, path, null, position, false, Cancellation);
}
