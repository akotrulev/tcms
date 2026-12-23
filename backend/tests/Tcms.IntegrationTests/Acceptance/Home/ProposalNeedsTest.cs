using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Acceptance.CaseMapping;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Refinement;
using Tcms.IntegrationTests.Acceptance.Sorting;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// The base of Q2's tests (plan 049): plan 039's <see cref="AssistTest"/> (a host with AI on and its own fake clock at
/// 2026-12-16 09:00 UTC; Acme's <c>ALP</c> and <c>BET</c>, and Umbra) with <c>Nora</c>, a Member of Alpha and the reader of
/// most cases. Everything is arranged through the API except AI jobs, which are the harness's <c>agent.check</c> rows, and
/// the instants no operation sets. No model is called.
/// </summary>
public abstract class ProposalNeedsTest : AssistTest
{
    protected const string AlphaKey = "ALP";

    private readonly Dictionary<Guid, string> assistants = [];
    private Guid nora;
    private int caseNumber;

    /// <summary>A Member of Alpha.</summary>
    protected Guid Nora => nora;

    [SetUp]
    public async Task SeedNoraAsync()
    {
        caseNumber = 0;
        assistants.Clear();
        nora = await Seed.TrackerMemberAsync(World.Company, "Nora Member", RoleIds.Member, [World.Alpha], Cancellation);
    }

    // ---- reading Home ----

    protected async Task<NeedsYou> ProposalHomeAsync(Guid userId) =>
        await new ProposalHomeClient(Ai, await SessionAsync(userId)).NeedsYouAsync(Cancellation);

    /// <summary>The items of <paramref name="kind"/> that <paramref name="userId"/>'s Home lists, oldest first as served.</summary>
    protected async Task<IReadOnlyList<NeedsYouItem>> ProposalItemsAsync(Guid userId, NeedsYouKind kind) =>
        (await ProposalHomeAsync(userId)).Items.Where(item => item.Kind == kind).ToList();

    /// <summary>The issue key and the group of each item of a per-issue kind.</summary>
    protected async Task<IReadOnlyList<(string? Key, NeedsYouOwner Owner)>> ProposalIssueItemsAsync(Guid userId, NeedsYouKind kind) =>
        (await ProposalItemsAsync(userId, kind)).Select(item => (item.IssueKey, item.Owner)).ToList();

    /// <summary>What every item carries, whatever its kind.</summary>
    protected static void ProposalAssertShape(NeedsYouItem item, Guid projectId, string projectKey)
    {
        ArgumentNullException.ThrowIfNull(item);
        Assert.That(item.ProjectId, Is.EqualTo(projectId), "projectId");
        Assert.That(item.ProjectKey, Is.EqualTo(projectKey), "projectKey");
        Assert.That(item.Title, Is.Not.Empty, "title");
        Assert.That(item.Since, Is.Not.EqualTo(default(DateTimeOffset)), "since");
    }

    // ---- issues ----

    /// <summary>Files an issue in Alpha as the Manager; its key.</summary>
    protected async Task<string> ProposalFileAsync(string typeName, string title, Guid? assignee = null)
    {
        var issues = Ai.Issues(await SessionAsync(World.Mara));
        var body = IssueBodies.New(World.Alpha, await issues.TypeIdAsync(World.Alpha, typeName, Cancellation), title);
        if (assignee is { } person)
        {
            body.With("assigneeId", person);
        }

        return (await issues.CreateAsync(body, Cancellation)).Key;
    }

    // ---- proposed areas ----

    /// <summary>A story per name, each carrying that name as its proposed area: a Member's <c>apply</c> of an unknown area.</summary>
    protected async Task ProposalProposeAreasAsync(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var probe = new ApplyProbe(Suite.SuperuserConnectionString, World.Company);
        var answers = new List<CaseBody>();
        foreach (var (name, index) in names.Select((name, index) => (name, index)))
        {
            var key = await ProposalFileAsync("Story", $"Story needing {name} {index}");
            await probe.WaitingAsync(key, index, Cancellation);
            answers.Add(ApplyAnswers.Answer(key, area: name));
        }

        await new ApplyClient(Ai, await SessionAsync(World.Milo)).ApplyAsync(World.Alpha, answers, Cancellation);
    }

    protected async Task<ApplyClient> ProposalSortingAsync(Guid userId) => new(Ai, await SessionAsync(userId));

    // ---- refinement ----

    /// <summary>
    /// <paramref name="asker"/> asks for a refinement, runs the job on their page and files <paramref name="filing"/> with the
    /// run's credential: a round that person asked for.
    /// </summary>
    protected async Task ProposalAskedRoundAsync(Guid asker, string key, CaseBody filing)
    {
        var asked = await new RequestClient(Ai, await SessionAsync(asker)).AskRawAsync(key, RequestBodies.Ask(), Cancellation);
        Expect(asked, HttpStatusCode.Accepted);
        var jobId = ApiClient.Deserialize<RefinementRequest>(asked).JobId;
        var claim = await Ai.AiJobs(await SessionAsync(asker)).ClaimRawAsync(World.Alpha, jobId, Cancellation);
        Expect(claim, HttpStatusCode.OK);
        var run = ApiClient.Deserialize<AiJobRun>(claim);
        await new RequestClient(Ai, run.Credential.Token).FileAsync(key, filing, Cancellation);
        await ReportAsync(run.LeaseId, Result("DONE"));
    }

    /// <summary>A round the server agent files itself. Takes the gateway's claim, so call it while no other job waits.</summary>
    protected async Task ProposalServerAgentRoundAsync(string key, CaseBody filing)
    {
        var agent = await AgentCredentialAsync();
        await new RequestClient(Ai, agent).FileAsync(key, filing, Cancellation);
    }

    // ---- cases ----

    /// <summary>The token of <paramref name="userId"/>'s one assistant in Alpha, connected at its first use.</summary>
    protected async Task<string> ProposalAssistantAsync(Guid userId)
    {
        if (!assistants.TryGetValue(userId, out var secret))
        {
            secret = (await AssistantAsync(userId, World.Alpha)).Secret;
            assistants[userId] = secret;
        }

        return secret;
    }

    /// <summary>An approved case of Alpha; its key.</summary>
    protected async Task<string> ProposalSeedCaseAsync()
    {
        caseNumber++;
        var row = new CaseRow($"TC-{caseNumber}", caseNumber, $"Refund check {caseNumber}") { Lifecycle = "APPROVED" };
        await Seed.CaseAsync(World.Company, World.Alpha, row, Cancellation);
        return row.Key;
    }

    /// <summary><paramref name="userId"/>'s assistant suggests a new case for the issue.</summary>
    protected async Task ProposalSuggestCaseAsync(Guid userId, string key)
    {
        var caseKey = await ProposalSeedCaseAsync();
        var outcome = await new SuggestClient(Ai, await ProposalAssistantAsync(userId)).SuggestAsync(key, [(caseKey, "Checks the refund")], Cancellation);
        Assert.That(outcome.Items.Single().Added, Is.True, $"arranging a suggestion on {key}");
    }

    /// <summary><paramref name="userId"/>'s assistant proposes a new case for the issue; the proposal's id.</summary>
    protected async Task<Guid> ProposalProposeCaseAsync(Guid userId, string key)
    {
        var response = await Ai.AiProposals(await ProposalAssistantAsync(userId)).FileRawAsync(
            World.Alpha, IssueProposalBodies.Filing($"Proposed for {key}", key, "No case covers it."), null, Cancellation);
        Expect(response, HttpStatusCode.Created);
        return ApiClient.Deserialize<IssueProposalDto>(response).Id;
    }

    /// <summary><paramref name="userId"/> files a proposal tied to no issue in <paramref name="projectId"/>; its id.</summary>
    protected async Task<Guid> ProposalProposeUntiedAsync(Guid userId, Guid projectId, string title)
    {
        var proposals = Ai.AiProposals(await SessionAsync(userId));
        var filed = await proposals.FileAsync(
            projectId, ProposalBodies.Minimal(title), null, HttpStatusCode.Created, Cancellation);
        return filed.Id;
    }

    protected async Task ProposalRejectCaseAsync(Guid userId, Guid proposalId) =>
        Expect(
            await Ai.AiProposals(await SessionAsync(userId)).RejectRawAsync(World.Alpha, proposalId, null, Cancellation),
            HttpStatusCode.OK);

    // ---- releases ----

    /// <summary>
    /// The issue goes into <c>Main</c>'s open release, the Manager cuts it, and the one part, of no area, is given to
    /// <paramref name="owner"/>.
    /// </summary>
    protected async Task ProposalCutWithOwnerAsync(string key, Guid owner)
    {
        var session = await SessionAsync(World.Mara);
        var issues = Ai.Issues(session);
        var stack = (await Ai.Stacks(session).ListAsync(World.Alpha, false, Cancellation)).Single();
        await issues.UpdateAsync(key, new CaseBody().With("stackId", stack.Id), Cancellation);
        await issues.IncludeAsync(key, Cancellation);
        var release = (await Ai.Stacks(session).ListAsync(World.Alpha, false, Cancellation)).Single().OpenRelease!.Id;
        var cuts = new AreaClient(Ai, session);
        await cuts.CutAsShownAsync(release, Cancellation);
        await cuts.SetAreaAsync(release, AreaBodies.Area(null, 1, owner, null), Cancellation);
    }

    // ---- reviews ----

    /// <summary>Plan reviews switched on for Alpha.</summary>
    protected async Task ProposalEnablePlanReviewsAsync() =>
        await Ai.Projects(await SessionAsync(World.Mara)).UpdateSettingsAsync(
            World.Alpha, new ReviewSettingsDto { ReviewEnabledPlan = true }, HttpStatusCode.OK, Cancellation);

    // ---- AI jobs ----

    /// <summary>A job row dated <paramref name="createdAt"/> that only a person's page can run.</summary>
    protected Task<Guid> ProposalPersonJobAsync(Guid projectId, Guid asker, DateTimeOffset createdAt) =>
        JobAsync(projectId, Due() with { CreatedAt = createdAt, Unattended = false, RequestedBy = asker });

    /// <summary>A job row the server agent may run, asked for by <paramref name="asker"/> when there is one.</summary>
    protected Task<Guid> ProposalAgentJobAsync(Guid projectId, Guid? asker, DateTimeOffset createdAt) =>
        JobAsync(projectId, Due() with { CreatedAt = createdAt, RequestedBy = asker });

    /// <summary>A job created and failed at <paramref name="at"/>, asked for by <paramref name="asker"/> when there is one.</summary>
    protected async Task<Guid> ProposalFailedJobAsync(Guid projectId, Guid? asker, DateTimeOffset at)
    {
        var jobId = await JobAsync(
            projectId,
            Due() with { CreatedAt = at, Status = "FAILED", Unattended = asker is null, RequestedBy = asker, Attempts = 1 });
        await Rows.ExecuteAsync(
            "UPDATE ai_job SET finished_at = @at WHERE id = @id", Cancellation, ("at", at.ToUniversalTime()), ("id", jobId));
        return jobId;
    }

    protected async Task ProposalCancelJobAsync(Guid userId, Guid jobId) =>
        Expect(
            await Ai.AiJobs(await SessionAsync(userId)).CancelRawAsync(World.Alpha, jobId, Cancellation),
            HttpStatusCode.OK);

    /// <summary>2026-12-<paramref name="day"/> at <paramref name="hour"/>:<paramref name="minute"/> UTC.</summary>
    protected static DateTimeOffset ProposalAt(int day, int hour, int minute) => new(2026, 12, day, hour, minute, 0, TimeSpan.Zero);
}
