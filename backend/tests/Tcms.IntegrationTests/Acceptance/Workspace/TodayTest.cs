using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.CaseMapping;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Workspace;

/// <summary>
/// The base of Today's tests: plan 047's <see cref="ReleaseCaseTest"/> (stack <c>Backend</c> with its open release <c>2.4.0</c>) with a
/// second Member, <see cref="Nora"/>. <c>Milo</c> is <see cref="StacksWorld.Member"/>. The harness clock stands still, so every instant a
/// list is ordered or dated by is written by SQL.
/// </summary>
public abstract class TodayTest : ReleaseCaseTest
{
    private StackActor? nora;
    private Guid suite;

    protected StackActor Nora => nora ?? throw new InvalidOperationException("The second Member is not seeded.");

    [SetUp]
    public async Task SeedNoraAndTheSuiteAsync()
    {
        var id = await Seed.TrackerMemberAsync(
            World.Company, "Nora Tester", RoleIds.Member, [World.Project, World.OtherProject], Cancellation);
        nora = new StackActor(id, await IssuedSessionAsync(id, World.Company));
        suite = await Seed.SuiteAsync(
            World.Company, World.Project, new SuiteRow("TS-7", 7, "Today", "APPROVED"), Cancellation);
    }

    protected static DateTimeOffset TodayDaysAgo(int days) => TargetNow.AddDays(-days);

    protected Task<Today> TodayReadAsync(StackActor actor, Guid? projectId = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new TodayClient(Api, actor.Token).GetAsync(projectId, Cancellation);
    }

    /// <summary>A case of the project, estimated at <paramref name="estimatedSec"/> seconds or not at all.</summary>
    protected async Task<ReleaseCaseRef> TodayCaseAsync(string title, int? estimatedSec = null)
    {
        var body = CaseBody.NewCase(title, suite)
            .With("automationStatus", "AUTOMATED")
            .With("automationKey", $"com.acme.TodayTest#{Ids.NewId():N}")
            .With("estimatedDurationSec", estimatedSec);
        var created = await Api.Cases(World.Manager.Token)
            .CreateJsonAsync(World.Project, body, null, HttpStatusCode.Created, Cancellation);
        return new ReleaseCaseRef(created.Id, created.Key, title);
    }

    /// <summary>A Done task in the Backend release holding <paramref name="cases"/>, last done at <paramref name="doneAt"/>.</summary>
    protected Task<string> TodayStoryAsync(string title, DateTimeOffset doneAt, params ReleaseCaseRef[] cases) =>
        TodayStoryInAsync(Backend, title, doneAt, cases);

    /// <summary>The same in the open release of <paramref name="of"/>.</summary>
    protected async Task<string> TodayStoryInAsync(StackIds of, string title, DateTimeOffset doneAt, params ReleaseCaseRef[] cases)
    {
        var key = await TaskInAsync(of, title, Payments);
        await DoneAsync(key);
        await ReleaseCaseLinkAsync(key, cases);
        await TodayDoneAtAsync(key, doneAt);
        return key;
    }

    /// <summary>A task that only targets the Backend release, so its work is not in it, holding <paramref name="cases"/>.</summary>
    protected async Task<string> TodayTargetingAsync(string title, params ReleaseCaseRef[] cases)
    {
        var key = await FileAsync("Task", title, Payments);
        await TargetingAsync(key, Backend);
        await ReleaseCaseLinkAsync(key, cases);
        return key;
    }

    /// <summary>The issue was last done at <paramref name="at"/>: its status time, its done time and its entry into the release alike.</summary>
    protected Task TodayDoneAtAsync(string key, DateTimeOffset at) =>
        SqlAsync(
            "UPDATE issue SET status_entered_at = @at, done_at = @at, release_included_at = @at WHERE issue_key = @key",
            ("at", at),
            ("key", key));

    /// <summary>The Member moves the issue to Done, and the history says it happened at <paramref name="at"/>.</summary>
    protected async Task TodayMovedToDoneAsync(string key, DateTimeOffset at)
    {
        await VerdictMoveAsync(key, IssueStatusRole.DONE);
        await SqlAsync(
            """
            UPDATE audit_event SET occurred_at = @at
             WHERE action = 'issue.moved' AND changes->>'to' = 'Done' AND occurred_at > @at
               AND target_ids @> ARRAY(SELECT id FROM issue WHERE issue_key = @key)
            """,
            ("at", at),
            ("key", key));
    }

    /// <summary>
    /// The reopened issue's row keeps <paramref name="firstDoneAt"/> and is still in its release, which a move out of the
    /// <c>DONE</c> role takes it out of, so SQL puts it back.
    /// </summary>
    protected Task TodayReopenedButBuiltAsync(string key, DateTimeOffset firstDoneAt) =>
        SqlAsync(
            "UPDATE issue SET done_at = @at, release_included_at = @at WHERE issue_key = @key",
            ("at", firstDoneAt),
            ("key", key));

    protected Task TodayAssignAsync(string key, Guid userId) =>
        Api.Issues(World.Manager.Token).UpdateAsync(key, new CaseBody().With("assigneeId", userId), Cancellation);

    /// <summary>A run <paramref name="tester"/> makes over <paramref name="cases"/> for <paramref name="version"/> of stack <c>Backend</c>.</summary>
    protected async Task<ReleaseCaseRun> TodayRunAsync(StackActor tester, string version, params ReleaseCaseRef[] cases)
    {
        ArgumentNullException.ThrowIfNull(tester);
        ArgumentNullException.ThrowIfNull(cases);
        var body = RunBodies.OnCases($"Today {Ids.NewId():N}", cases.Select(item => item.Id).ToArray())
            .With("releaseVersion", version)
            .With("releaseStack", "Backend");
        var runs = Api.Runs(tester.Token);
        var run = await runs.CreateAsync(World.Project, body, null, HttpStatusCode.Created, Cancellation);
        var detail = await runs.GetAsync(World.Project, run.Id, HttpStatusCode.OK, Cancellation);
        return new ReleaseCaseRun(run.Id, run.Key, detail.Executions.ToDictionary(row => row.CaseId, row => row.Id));
    }

    /// <summary><paramref name="tester"/> records the project's status of <paramref name="kind"/> for the case in the run.</summary>
    protected async Task TodayRecordAsync(StackActor tester, ReleaseCaseRun run, ReleaseCaseRef testCase, string kind)
    {
        ArgumentNullException.ThrowIfNull(tester);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(testCase);
        var status = await RunRows.StatusIdAsync(World.Company, World.Project, kind, Cancellation);
        await Api.Runs(tester.Token).RecordAsync(
            World.Project, run.Id, run.Executions[testCase.Id], ResultBodies.Verdict(status), null, HttpStatusCode.OK, Cancellation);
    }

    /// <summary>The result of the case in the run was recorded at <paramref name="at"/>.</summary>
    protected Task TodayExecutedAtAsync(ReleaseCaseRun run, ReleaseCaseRef testCase, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(testCase);
        return SqlAsync(
            "UPDATE test_execution SET executed_at = @at WHERE run_id = @run AND case_id = @case",
            ("at", at),
            ("run", run.Id),
            ("case", testCase.Id));
    }

    /// <summary>A task of <paramref name="projectId"/> in no release, assigned to <paramref name="assigneeId"/> and blocked since <paramref name="at"/>.</summary>
    protected async Task<string> TodayBlockedAsync(Guid projectId, string title, Guid assigneeId, DateTimeOffset at)
    {
        var issues = Api.Issues(World.Manager.Token);
        var type = await issues.TypeIdAsync(projectId, "Task", Cancellation);
        var key = (await issues.CreateAsync(IssueBodies.New(projectId, type, title), Cancellation)).Key;
        await TodayAssignAsync(key, assigneeId);
        await issues.BlockAsync(key, "Waiting on the bank's test account", Cancellation);
        await SqlAsync("UPDATE issue SET blocked_at = @at WHERE issue_key = @key", ("at", at), ("key", key));
        return key;
    }

    /// <summary>Stack <c>Web</c> with one done task, cut at <paramref name="cutAt"/>: its part has no owner and waits on anyone.</summary>
    protected async Task<Guid> TodayUnownedPartAsync(DateTimeOffset cutAt)
    {
        var web = await Flow.StackAsync("Web", "2.5.0");
        var key = await TaskInAsync(web, "Sign in with a passkey", Search);
        await DoneAsync(key);
        await CutAsync(web.Release);
        await SqlAsync("UPDATE release SET cut_at = @at WHERE id = @id", ("at", cutAt), ("id", web.Release));
        return web.Release;
    }

    protected Task TodayTargetDateAsync(Guid releaseId, DateOnly date) =>
        SqlAsync("UPDATE release SET target_date = @date WHERE id = @id", ("date", date), ("id", releaseId));

    protected Task TodayArchiveAsync(Guid projectId) =>
        Api.Projects(World.Manager.Token).ArchiveAsync(projectId, new ProjectArchiveInput(true), HttpStatusCode.OK, Cancellation);

    /// <summary>A credential of Milo's that holds <c>project:read</c>: <c>assistant</c> or <c>token</c>.</summary>
    protected async Task<StackActor> TodayCredentialAsync(string kind)
    {
        if (kind == "assistant")
        {
            return World.MemberAssistant;
        }

        var secret = SecretMint.ApiToken();
        await Seed.ApiTokenAsync(World.Company, World.Member.Id, RoleIds.Member, secret, null, Cancellation);
        return new StackActor(World.Member.Id, secret.Secret);
    }

    /// <summary>
    /// A caller and a project id they may not ask for: <c>ungranted</c> (a Member of the other project asking for this one),
    /// <c>archived</c>, <c>foreign</c> (Umbra's) or <c>unknown</c> (nobody's).
    /// </summary>
    protected async Task<(StackActor Caller, Guid ProjectId)> TodayUnreadableAsync(string which)
    {
        switch (which)
        {
            case "ungranted":
                return (await ReleaseCaseOtherProjectMemberAsync(), World.Project);
            case "archived":
                await TodayArchiveAsync(World.OtherProject);
                return (World.Member, World.OtherProject);
            case "foreign":
                return (World.Member, World.UmbraProject);
            case "unknown":
                return (World.Member, Ids.NewId());
            default:
                throw new ArgumentOutOfRangeException(nameof(which), which, "No such project.");
        }
    }
}
