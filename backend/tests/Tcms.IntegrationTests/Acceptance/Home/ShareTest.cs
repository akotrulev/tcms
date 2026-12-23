using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.PullRequests;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>A stack and the release it has open.</summary>
public sealed record ShareStack(Guid Stack, Guid Release);

/// <summary>
/// The base of Q4's tests (plan 049): plan 039's <see cref="AssistTest"/> world, so every test has its own host, clock and AI, plus
/// <c>Nora</c>, a Member of Alpha and the reader. The clock starts at 2026-12-16 09:00 UTC and only moves forward; two operations of
/// one actor at one instant are one change. Alpha and Beta are measured from 2026-12-16, since <c>ai_share_from</c> defaults to the
/// database's real date. The outbox never runs by itself on this host, so only <see cref="DeliverAsync"/> drains it.
/// </summary>
public abstract class ShareTest : AssistTest
{
    private Guid nora;

    protected Guid Nora => nora;

    protected static DateOnly FirstDayMeasured => new(2026, 12, 16);

    protected override void Customize(IWebHostBuilder builder) => builder.UseSetting("Tcms:Outbox:Enabled", "false");

    [SetUp]
    public async Task SeedTheReaderAsync()
    {
        nora = await Seed.TrackerMemberAsync(World.Company, "Nora Reader", RoleIds.Member, [World.Alpha], Cancellation);
        await Seed.CompanyReadBaselineAsync(World.Company, Cancellation);
        await MeasureFromAsync(World.Alpha, FirstDayMeasured);
        await MeasureFromAsync(World.Beta, FirstDayMeasured);
    }

    // ---- the clock ----

    protected static DateTimeOffset Utc(int year, int month, int day, int hour = 0, int minute = 0, int second = 0) =>
        new(year, month, day, hour, minute, second, TimeSpan.Zero);

    protected void At(DateTimeOffset instant) => Host.Time.SetUtcNow(instant);

    protected void NextSecond() => Host.Time.Advance(TimeSpan.FromSeconds(1));

    // ---- who ----

    protected Task<string> AsAsync(Guid userId) => SessionAsync(userId, userId == World.Otto ? World.Umbra : null);

    protected async Task<ShareClient> ShareClientOfAsync(Guid userId) => new(Ai, await AsAsync(userId));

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

    /// <summary>A token of an assistant <paramref name="owner"/> connected from outside the product.</summary>
    protected async Task<string> AssistantTokenAsync(Guid owner, Guid project) => (await AssistantAsync(owner, project)).Secret;

    /// <summary>The in-app assistant's credential for <paramref name="owner"/> on <paramref name="project"/>.</summary>
    protected async Task<string> InAppTokenAsync(Guid owner, Guid project) => (await OpenSessionAsync(owner, project)).Token;

    /// <summary>A credential that is not allowed to write a digest, by the name the test case gives it.</summary>
    protected async Task<string> PersonOrOutsiderTokenAsync(string writer) => writer switch
    {
        "a session" => await AsAsync(Nora),
        "a person's token" => await PersonalTokenAsync(Nora),
        "an outside assistant" => await AssistantTokenAsync(Nora, World.Alpha),
        "CI" => await CiTokenAsync(World.Alpha),
        _ => throw new ArgumentOutOfRangeException(nameof(writer), writer, "Not a writer of TD2's table."),
    };

    // ---- what happens to issues ----

    protected async Task<string> FileAsync(Guid by, Guid project, string title, Guid? assignee = null, Guid? stackId = null)
    {
        var issues = Ai.Issues(await AsAsync(by));
        var body = IssueBodies.New(project, await issues.TypeIdAsync(project, "Task", Cancellation), title);
        if (assignee is not null)
        {
            body.With("assigneeId", assignee);
        }

        if (stackId is not null)
        {
            body.With("stackId", stackId);
        }

        return (await issues.CreateAsync(body, Cancellation)).Key;
    }

    protected async Task CommentAsync(string bearer, string key) =>
        Expect(await Ai.Issues(bearer).CommentRawAsync(key, "Noted", Cancellation), HttpStatusCode.Created);

    protected async Task RetitleAsync(string bearer, string key, string title) =>
        await Ai.Issues(bearer).UpdateAsync(key, new CaseBody().With("title", title), Cancellation);

    protected async Task<IssueStatusRef> StatusAsync(Guid project, IssueStatusRole role)
    {
        var workflow = await Ai.Workflows(await AsAsync(ManagerOf(project))).GetAsync(project, Cancellation);
        return workflow.Statuses.Single(status => status.Role == role);
    }

    protected async Task MoveAsync(string bearer, string key, IssueStatusRole role) =>
        await Ai.Issues(bearer).TransitionAsync(key, (await StatusAsync(World.Alpha, role)).Id, Cancellation);

    protected async Task<RestResponse> MoveRawAsync(string bearer, string key, IssueStatusRole role) =>
        await Ai.Issues(bearer).TransitionRawAsync(key, (await StatusAsync(World.Alpha, role)).Id, Cancellation);

    protected async Task DeleteAsync(string bearer, string key) =>
        Expect(await Ai.Issues(bearer).DeleteRawAsync(key, Cancellation), HttpStatusCode.NoContent);

    /// <summary>Alpha's review-to-close: the assignee can no longer finish their own issue.</summary>
    protected async Task TurnReviewToCloseOnAsync()
    {
        var response = await Ai.Projects(await AsAsync(World.Mara)).UpdateSettingsRawAsync(
            World.Alpha,
            new ProjectSettingsUpdate(
                authorMayApproveOwnWork: false,
                editAfterApproval: EditAfterApproval.RETAIN,
                releaseAreaLimit: 9,
                requireApprovedCaseForRun: false,
                requiredPeerReviews: 0,
                reviewEnabledCase: false,
                reviewEnabledDoc: false,
                reviewEnabledIssue: true,
                reviewEnabledPlan: false,
                reviewEnabledSuite: false,
                trackTime: null),
            Cancellation);
        Expect(response, HttpStatusCode.OK);
    }

    /// <summary>Alpha's workflow loses the move from the issue's status to In review.</summary>
    protected async Task ForbidTheMoveToReviewAsync(string key)
    {
        var issue = await Ai.Issues(await AsAsync(World.Mara)).GetAsync(key, Cancellation);
        var review = await StatusAsync(World.Alpha, IssueStatusRole.IN_REVIEW);
        await Seed.RemoveIssueMoveAsync(World.Company, World.Alpha, issue.Status.Name, review.Name, Cancellation);
    }

    // ---- stacks and releases ----

    protected async Task<ShareStack> StackAsync(string name, string firstVersion)
    {
        var created = await Ai.Stacks(await AsAsync(World.Mara)).CreateAsync(
            World.Alpha,
            new CaseBody().With("name", name).With("firstVersion", firstVersion),
            null,
            HttpStatusCode.Created,
            Cancellation);
        return new ShareStack(created.Id, created.OpenRelease!.Id);
    }

    protected Task<Guid> MainStackAsync() =>
        new StackProbe(Suite.OwnerConnectionString).StackIdAsync(World.Company, World.Alpha, "Main", Cancellation);

    protected Task PlaceAsync(string key, ShareStack stack) =>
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
        var repository = await Seed.RepositoryRowAsync(
            World.Company, World.Alpha, "acme-shop", await MainStackAsync(), Cancellation);
        var manager = await AsAsync(World.Mara);
        var shown = await new GithubConnectionClient(Ai, manager)
            .ConnectAsync(World.Alpha, repository, HttpStatusCode.Created, Cancellation);
        var path = new Uri(shown.Connection.HookUrl).AbsolutePath;
        return new Hook(Guid.Parse(path.Split('/')[^1]), repository, World.Alpha, World.Company, path, shown.Secret, "acme/shop", manager);
    }

    /// <summary>One signed delivery, applied at the clock's instant.</summary>
    protected async Task DeliverAsync(Hook hook, PullRequestPayload payload)
    {
        ArgumentNullException.ThrowIfNull(hook);
        ArgumentNullException.ThrowIfNull(payload);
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

    protected Task MeasureFromAsync(Guid project, DateOnly day) =>
        SqlAsync(CompanyOf(project), "UPDATE project SET ai_share_from = @day WHERE id = @project", ("day", day), ("project", project));

    protected Task ArchiveProjectAsync(Guid project) =>
        SqlAsync(
            CompanyOf(project),
            "UPDATE project SET archived_at = @at WHERE id = @project",
            ("at", Now.ToUniversalTime()),
            ("project", project));

    /// <summary>
    /// One history row naming every issue of <paramref name="keys"/>, by <paramref name="actor"/> now: a bulk operation as the audit
    /// trail stores it. No issue operation writes such a row today, so it is staged.
    /// </summary>
    protected Task BulkHistoryRowAsync(Guid actor, params string[] keys) =>
        SqlAsync(
            World.Company,
            """
            INSERT INTO audit_event (id, company_id, project_id, actor_user_id, action, target_type, target_ids, changes, occurred_at)
            SELECT @id, @company, @project, @actor, 'issue.updated', 'issue', array_agg(id), '{}', @at
              FROM issue WHERE project_id = @project AND issue_key = ANY(@keys)
            """,
            ("id", Ids.NewId()),
            ("company", World.Company),
            ("project", World.Alpha),
            ("actor", actor),
            ("at", Now.ToUniversalTime()),
            ("keys", keys));

    /// <summary>The actions in the history of Alpha's issue <paramref name="key"/>.</summary>
    protected async Task<IReadOnlyList<string>> HistoryActionsAsync(string key)
    {
        var rows = await Rows.RowsAsync(
            """
            SELECT a.action FROM audit_event a
              JOIN issue i ON i.id = ANY(a.target_ids)
             WHERE a.target_type = 'issue' AND i.project_id = @project AND i.issue_key = @key
            """,
            Cancellation,
            ("project", World.Alpha),
            ("key", key));
        return rows.Select(row => (string)row["action"]!).ToList();
    }

    // ---- TD2's worked numbers ----

    /// <summary>W-SH: eight changes of Alpha, one a minute from 09:00 to 09:07 — AI 1, people 6, automatic 1.</summary>
    protected async Task PerformHalfUpDayAsync()
    {
        var assistant = await AssistantTokenAsync(Nora, World.Alpha);
        var ci = await CiTokenAsync(World.Alpha);
        var first = await FileAsync(World.Mara, World.Alpha, "HS-1");
        At(Utc(2026, 12, 16, 9, 1));
        var second = await FileAsync(World.Mara, World.Alpha, "HS-2");
        At(Utc(2026, 12, 16, 9, 2));
        await RetitleAsync(await AsAsync(World.Mara), first, "HS-1 retitled");
        At(Utc(2026, 12, 16, 9, 3));
        await CommentAsync(await AsAsync(World.Milo), first);
        At(Utc(2026, 12, 16, 9, 4));
        await MoveAsync(await AsAsync(World.Milo), second, IssueStatusRole.WORKING);
        At(Utc(2026, 12, 16, 9, 5));
        await CommentAsync(await AsAsync(World.Milo), second);
        At(Utc(2026, 12, 16, 9, 6));
        await CommentAsync(assistant, first);
        At(Utc(2026, 12, 16, 9, 7));
        await CommentAsync(ci, second);
    }

    /// <summary>W-T's second project, Beta, after W-SH: AI 3, people 1. Nora and Milo join Beta first.</summary>
    protected async Task PerformSecondProjectDayAsync()
    {
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, Nora, World.Beta, Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, World.Milo, World.Beta, Cancellation);
        var assistant = await AssistantTokenAsync(Nora, World.Beta);
        At(Utc(2026, 12, 16, 9, 8));
        var key = await FileAsync(World.Milo, World.Beta, "QT-1");
        NextSecond();
        await CommentAsync(assistant, key);
        NextSecond();
        await CommentAsync(assistant, key);
        NextSecond();
        await CommentAsync(assistant, key);
    }

    // ---- reading figures ----

    protected static ChangeCounts Counts(int ai, int people, int automatic, int? percent) =>
        new(ai: ai, automatic: automatic, people: people, percent: percent);

    protected static ChangeCounts NoChange => Counts(0, 0, 0, null);

    protected static ProjectAiShare ProjectOf(AiShare share, Guid project)
    {
        ArgumentNullException.ThrowIfNull(share);
        var found = share.Projects.Where(row => row.ProjectId == project).ToList();
        Assert.That(found, Has.Count.EqualTo(1), $"the share holds project {project} once");
        return found[0];
    }

    protected static (DateOnly Week, ChangeCounts Counts)[] WeeksOf(IReadOnlyList<ShareWeek> weeks) =>
        weeks.Select(week => (CalendarDay.On(week.WeekStart), week.Counts)).ToArray();
}
