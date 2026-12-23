using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.PullRequests;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>A stack and the release it has open.</summary>
public sealed record ActivityStack(Guid Stack, Guid Release);

/// <summary>
/// The base of Q3's tests (plan 049): plan 039's <see cref="AssistTest"/> world, so every test has its own host, clock and AI, plus
/// <c>Nora</c>, a Member of Alpha and the reader. The clock starts at 2026-12-16 09:00 UTC and only moves forward; a test arranges the
/// oldest first. The outbox never runs by itself on this host, so only <see cref="MergeAsync"/> drains it and no sorting job appears
/// among the jobs a test stages.
/// </summary>
public abstract class ActivityTest : AssistTest
{
    private Guid nora;

    protected Guid Nora => nora;

    protected override void Customize(IWebHostBuilder builder) => builder.UseSetting("Tcms:Outbox:Enabled", "false");

    [SetUp]
    public async Task SeedTheReaderAsync()
    {
        nora = await Seed.TrackerMemberAsync(World.Company, "Nora Reader", RoleIds.Member, [World.Alpha], Cancellation);
        await Seed.CompanyReadBaselineAsync(World.Company, Cancellation);
    }

    // ---- the clock ----

    protected static DateTimeOffset Utc(int year, int month, int day, int hour = 0, int minute = 0, int second = 0) =>
        new(year, month, day, hour, minute, second, TimeSpan.Zero);

    protected void At(DateTimeOffset instant) => Host.Time.SetUtcNow(instant);

    protected void Minute() => Host.Time.Advance(TimeSpan.FromMinutes(1));

    // ---- who ----

    /// <summary>A session of <paramref name="userId"/> signed at the host's clock now.</summary>
    protected Task<string> AsAsync(Guid userId) => SessionAsync(userId, userId == World.Otto ? World.Umbra : null);

    protected Guid ManagerOf(Guid project) =>
        project == World.Beta ? World.Bella : project == World.UmbraProject ? World.Otto : World.Mara;

    protected Guid CompanyOf(Guid project) => project == World.UmbraProject ? World.Umbra : World.Company;

    /// <summary>A personal token of <paramref name="owner"/> with the Member role on Alpha.</summary>
    protected async Task<string> PersonalTokenAsync(Guid owner)
    {
        var secret = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, owner, RoleIds.Member, World.Alpha, $"personal-{Ids.NewId():N}", secret, Cancellation);
        return secret.Secret;
    }

    // ---- reading ----

    protected async Task<ActivityClient> ActivityClientOfAsync(Guid userId) => new(Ai, await AsAsync(userId));

    protected async Task<HomeActivity> ActivityOfAsync(Guid userId, string? since = null) =>
        await (await ActivityClientOfAsync(userId)).GetAsync(null, since, Cancellation);

    protected static DoneItem DoneIssue(HomeActivity activity, string key)
    {
        ArgumentNullException.ThrowIfNull(activity);
        var found = activity.Done.Where(item => item.Kind == DoneKind.ISSUE_DONE && item.IssueKey == key).ToList();
        Assert.That(found, Has.Count.EqualTo(1), $"done holds {key} once");
        return found[0];
    }

    // ---- issues ----

    protected async Task<string> FileAsync(
        Guid project, string title, string typeName = "Task", string? summary = null, Guid? assignee = null, Guid? areaId = null)
    {
        var issues = Ai.Issues(await AsAsync(ManagerOf(project)));
        var body = IssueBodies.New(project, await issues.TypeIdAsync(project, typeName, Cancellation), title);
        if (summary is not null)
        {
            body.With("summary", summary);
        }

        if (assignee is not null)
        {
            body.With("assigneeId", assignee);
        }

        if (areaId is not null)
        {
            body.With("areaId", areaId);
        }

        return (await issues.CreateAsync(body, Cancellation)).Key;
    }

    protected Task<string> FileAsync(string title) => FileAsync(World.Alpha, title);

    protected async Task<Guid> StatusIdAsync(Guid project, IssueStatusRole role)
    {
        var workflow = await Ai.Workflows(await AsAsync(ManagerOf(project))).GetAsync(project, Cancellation);
        return workflow.Statuses.Single(status => status.Role == role).Id;
    }

    /// <summary>The bearer moves the issue through the transition operation, so the history says who did it.</summary>
    protected async Task MoveWithAsync(string bearer, string key, IssueStatusRole role, Guid? project = null) =>
        await Ai.Issues(bearer).TransitionAsync(key, await StatusIdAsync(project ?? World.Alpha, role), Cancellation);

    protected async Task MoveAsync(Guid userId, string key, IssueStatusRole role, Guid? project = null) =>
        await MoveWithAsync(await AsAsync(userId), key, role, project);

    protected async Task CommentWithAsync(string bearer, string key) =>
        Expect(await Ai.Issues(bearer).CommentRawAsync(key, "Noted", Cancellation), HttpStatusCode.Created);

    /// <summary>Alpha tasks filed now, then each finished by Milo at its own instant, the oldest first.</summary>
    protected async Task<List<string>> FinishedAtAsync(params DateTimeOffset[] instants)
    {
        ArgumentNullException.ThrowIfNull(instants);
        var keys = new List<string>();
        for (var number = 1; number <= instants.Length; number++)
        {
            keys.Add(await FileAsync($"Finished {number}"));
        }

        foreach (var (key, instant) in keys.Zip(instants))
        {
            At(instant);
            await MoveAsync(World.Milo, key, IssueStatusRole.DONE);
        }

        return keys;
    }

    /// <summary><paramref name="count"/> Alpha tasks put in Working by their rows, which no move needs to say.</summary>
    protected async Task WorkingRowsAsync(int count)
    {
        var working = await StatusIdAsync(World.Alpha, IssueStatusRole.WORKING);
        for (var number = 1; number <= count; number++)
        {
            var key = await FileAsync($"Card {number}");
            await Seed.IssueInStatusRowAsync(World.Company, key, working, Now, Cancellation);
        }
    }

    // ---- stacks and releases ----

    protected async Task<ActivityStack> StackAsync(string name, string firstVersion)
    {
        var created = await Ai.Stacks(await AsAsync(World.Mara)).CreateAsync(
            World.Alpha,
            new CaseBody().With("name", name).With("firstVersion", firstVersion),
            null,
            HttpStatusCode.Created,
            Cancellation);
        return new ActivityStack(created.Id, created.OpenRelease!.Id);
    }

    /// <summary>An Alpha task Milo finishes, whose work is then in the stack's open release.</summary>
    protected async Task<string> DoneInReleaseAsync(ActivityStack stack, string title, Guid? areaId = null)
    {
        var key = await FileAsync(World.Alpha, title, areaId: areaId);
        await MoveAsync(World.Milo, key, IssueStatusRole.DONE);
        await PlaceAsync(key, stack);
        return key;
    }

    protected async Task<List<string>> DoneInReleaseAsync(ActivityStack stack, int count)
    {
        var keys = new List<string>();
        for (var number = 1; number <= count; number++)
        {
            keys.Add(await DoneInReleaseAsync(stack, $"Refunds {number}"));
        }

        return keys;
    }

    protected Task PlaceAsync(string key, ActivityStack stack) =>
        Seed.PlaceIssueRowAsync(World.Company, key, stack.Stack, stack.Release, Now, Cancellation);

    /// <summary>Mara cuts exactly what a preview taken now shows.</summary>
    protected async Task CutAsync(Guid release)
    {
        var cuts = new CutClient(Ai, await AsAsync(World.Mara));
        var preview = await cuts.PreviewAsync(release, Cancellation);
        var keys = preview.Contents.Issues.Select(issue => issue.Key).ToArray();
        await cuts.CutAsync(release, CutBodies.Of(keys, [], null, null), Cancellation);
    }

    // ---- pull requests ----

    /// <summary>A repository of Alpha's Main stack connected by Mara.</summary>
    protected async Task<Hook> ConnectRepositoryAsync()
    {
        var stack = await new StackProbe(Suite.OwnerConnectionString).StackIdAsync(World.Company, World.Alpha, "Main", Cancellation);
        var repository = await Seed.RepositoryRowAsync(World.Company, World.Alpha, "acme-shop", stack, Cancellation);
        var manager = await AsAsync(World.Mara);
        var shown = await new GithubConnectionClient(Ai, manager).ConnectAsync(World.Alpha, repository, HttpStatusCode.Created, Cancellation);
        var path = new Uri(shown.Connection.HookUrl).AbsolutePath;
        return new Hook(Guid.Parse(path.Split('/')[^1]), repository, World.Alpha, World.Company, path, shown.Secret, "acme/shop", manager);
    }

    /// <summary>A pull request naming the issue is opened and merged by signed deliveries, each applied before the next.</summary>
    protected async Task MergeAsync(Hook hook, int number, string key)
    {
        ArgumentNullException.ThrowIfNull(hook);
        await DeliverAsync(hook, hook.Opened(number, $"{key} change", 2 * number));
        await DeliverAsync(hook, hook.Merged(number, $"{key} change", (2 * number) + 1));
    }

    private async Task DeliverAsync(Hook hook, PullRequestPayload payload)
    {
        var body = payload.ToJson();
        var response = await new GithubDeliveryClient(Ai).PostRawAsync(
            hook.Path, "pull_request", body, DeliverySignature.Of(hook.Secret, body), "application/json", Cancellation);
        Expect(response, HttpStatusCode.Accepted);
        var passes = 0;
        int delivered;
        do
        {
            await using var scope = Host.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(World.Company);
            delivered = await OutboxBinding.DispatchDueAsync(scope.ServiceProvider, Cancellation);
        }
        while (delivered > 0 && ++passes < 5);
    }

    // ---- rows no operation can stage ----

    protected async Task SqlAsync(Guid company, string sql, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(Suite.OwnerConnectionString, company, Cancellation);
        await transaction.ExecuteAsync(sql, Cancellation, parameters);
        await transaction.CommitAsync(Cancellation);
    }

    protected Task ArchiveProjectAsync(Guid project) =>
        SqlAsync(
            CompanyOf(project),
            "UPDATE project SET archived_at = @at WHERE id = @project",
            ("at", Now.ToUniversalTime()),
            ("project", project));

    /// <summary>A digest of the project written now, about the day before; the write operation is plan 049 B5's.</summary>
    protected Task DigestRowAsync(Guid project, string body) =>
        SqlAsync(
            CompanyOf(project),
            """
            INSERT INTO project_digest (id, company_id, project_id, body, period_from, period_to, payer, written_at, written_by)
            VALUES (@id, @company, @project, @body, @from, @to, 'PERSON', @to, @by)
            """,
            ("id", Ids.NewId()),
            ("company", CompanyOf(project)),
            ("project", project),
            ("body", body),
            ("from", Now.AddDays(-1).ToUniversalTime()),
            ("to", Now.ToUniversalTime()),
            ("by", ManagerOf(project)));

    /// <summary>A job of <paramref name="kind"/> that reached <paramref name="status"/> at <paramref name="finishedAt"/>.</summary>
    protected async Task FinishedJobAsync(Guid project, string kind, string status, DateTimeOffset finishedAt)
    {
        var job = await JobAsync(
            project,
            new AiJobRow { CreatedAt = finishedAt.AddMinutes(-5), NextAttemptAt = finishedAt.AddMinutes(-5), Kind = kind, Status = status });
        await Rows.ExecuteAsync(
            "UPDATE ai_job SET finished_at = @at WHERE id = @id",
            Cancellation,
            ("at", finishedAt.ToUniversalTime()),
            ("id", job));
    }

    /// <summary>
    /// One thing for every list of the read: an issue in Working, a finished one, a cut release, a running run, a running and a finished
    /// AI job and a digest. The release and the run are rows, so the arrangement needs none of the release operations.
    /// </summary>
    protected async Task<ActivitySeeded> SeedEverythingAsync(Guid project, string digest)
    {
        var company = CompanyOf(project);
        var manager = ManagerOf(project);
        var working = await FileAsync(project, "Being worked");
        await MoveAsync(manager, working, IssueStatusRole.WORKING, project);
        var done = await FileAsync(project, "Finished");
        await MoveAsync(manager, done, IssueStatusRole.DONE, project);
        var stack = await Seed.StackRowAsync(company, project, "Web", 5, null, Cancellation);
        var release = await Seed.CutReleaseRowAsync(company, project, stack, "1.0.0", Now, Cancellation);
        var run = Ids.NewId();
        await SqlAsync(
            company,
            """
            INSERT INTO runbook_run (id, company_id, project_id, release_id, part, number, status, started_by, build, environment, started_at)
            VALUES (@id, @company, @project, @release, 1, 1, 'RUNNING', @by, 'build 1', 'uat', @at)
            """,
            ("id", run),
            ("company", company),
            ("project", project),
            ("release", release),
            ("by", manager),
            ("at", Now.ToUniversalTime()));
        await JobAsync(project, Due() with { Status = "RUNNING", Attempts = 1, LeaseUntil = Now.AddMinutes(10) });
        await FinishedJobAsync(project, "story.refine", "DONE", Now);
        await DigestRowAsync(project, digest);
        return new ActivitySeeded(working, done, release, run);
    }
}

/// <summary>What <see cref="ActivityTest.SeedEverythingAsync"/> made in one project.</summary>
public sealed record ActivitySeeded(string Working, string Done, Guid Release, Guid Run);
