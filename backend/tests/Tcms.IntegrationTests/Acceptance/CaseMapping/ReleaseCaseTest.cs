using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// The base of Q3's tests: plan 043's <see cref="VerdictTest"/> (the areas and stack <c>Backend</c> with its open release
/// <c>2.4.0</c>). Cases, links, runs and results all go through their operations; SQL only moves instants, because the harness
/// clock stands still.
/// </summary>
public abstract class ReleaseCaseTest : VerdictTest
{
    protected ReleaseCaseClient MemberCases => CasesAs(World.Member);

    protected ReleaseCaseClient CasesAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new ReleaseCaseClient(Api, actor.Token);
    }

    /// <summary>A draft, automated case; a CI report matches it by <paramref name="automationKey"/>.</summary>
    protected async Task<ReleaseCaseRef> ReleaseCaseCreateAsync(string title, string? automationKey = null)
    {
        var id = await Flow.CaseAsync(title, automationKey ?? $"com.acme.ReleaseCaseTest#{Ids.NewId():N}");
        var created = await Api.Cases(World.Manager.Token).GetAsync(World.Project, id, HttpStatusCode.OK, Cancellation);
        return new ReleaseCaseRef(id, created.Key, title);
    }

    /// <summary>The Member links exactly <paramref name="cases"/> to the issue, through <c>putIssueTestCases</c>.</summary>
    protected async Task ReleaseCaseLinkAsync(string key, params ReleaseCaseRef[] cases)
    {
        var response = await Api.Issues(World.Member.Token)
            .ReplaceTestCasesRawAsync(key, cases.Select(item => item.Id).ToList(), Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT /api/v1/issues/{key}/test-cases: {response.Content}");
    }

    /// <summary>A run over <paramref name="cases"/> the Member makes; a null version or stack is left unnamed.</summary>
    protected async Task<ReleaseCaseRun> ReleaseCaseRunAsync(
        string name, string? version, string? stack, params ReleaseCaseRef[] cases)
    {
        var body = RunBodies.OnCases(name, cases.Select(item => item.Id).ToArray())
            .With("releaseVersion", version)
            .With("releaseStack", stack);
        var run = await Api.Runs(World.Member.Token).CreateAsync(World.Project, body, null, HttpStatusCode.Created, Cancellation);
        var detail = await Api.Runs(World.Member.Token).GetAsync(World.Project, run.Id, HttpStatusCode.OK, Cancellation);
        return new ReleaseCaseRun(run.Id, run.Key, detail.Executions.ToDictionary(row => row.CaseId, row => row.Id));
    }

    /// <summary>A run of release <c>2.4.0</c> of stack <c>Backend</c>.</summary>
    protected Task<ReleaseCaseRun> ReleaseCaseBackendRunAsync(string name, params ReleaseCaseRef[] cases) =>
        ReleaseCaseRunAsync(name, "2.4.0", "Backend", cases);

    /// <summary>The Member records the project's status of <paramref name="kind"/> for the case in the run.</summary>
    protected async Task ReleaseCaseRecordAsync(ReleaseCaseRun run, ReleaseCaseRef testCase, string kind)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(testCase);
        var status = await RunRows.StatusIdAsync(World.Company, World.Project, kind, Cancellation);
        await Api.Runs(World.Member.Token).RecordAsync(
            World.Project, run.Id, run.Executions[testCase.Id], ResultBodies.Verdict(status), null, HttpStatusCode.OK, Cancellation);
    }

    protected async Task ReleaseCaseCompleteAsync(ReleaseCaseRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        await Api.Runs(World.Member.Token)
            .SetStatusAsync(World.Project, run.Id, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);
    }

    /// <summary>When the issue entered the status it is in now: for a Done issue, when it was last done.</summary>
    protected async Task<DateTimeOffset> ReleaseCaseDoneAtAsync(string key) =>
        (await Api.Issues(World.Member.Token).GetAsync(key, Cancellation)).StatusEnteredAt
        ?? throw new InvalidOperationException($"{key} carries no statusEnteredAt.");

    /// <summary>The recorded result is made to have been executed <paramref name="seconds"/> after the issue was done.</summary>
    protected Task ReleaseCaseExecutedAsync(ReleaseCaseRun run, ReleaseCaseRef testCase, string key, double seconds)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(testCase);
        return SqlAsync(
            """
            UPDATE test_execution
               SET executed_at = (SELECT status_entered_at FROM issue WHERE issue_key = @key) + make_interval(secs => @seconds)
             WHERE run_id = @run AND case_id = @case
            """,
            ("key", key),
            ("seconds", seconds),
            ("run", run.Id),
            ("case", testCase.Id));
    }

    /// <summary>The run is made to have been created <paramref name="minute"/> minutes into a fixed past day.</summary>
    protected Task ReleaseCaseCreatedAtAsync(ReleaseCaseRun run, int minute)
    {
        ArgumentNullException.ThrowIfNull(run);
        return SqlAsync(
            "UPDATE test_run SET created_at = TIMESTAMPTZ '2026-02-01T00:00:00Z' + make_interval(mins => @minute) WHERE id = @id",
            ("minute", minute),
            ("id", run.Id));
    }

    /// <summary>A minute passes for the checks, the issues' status times and the recorded results alike.</summary>
    protected async Task ReleaseCaseLetTimePassAsync()
    {
        await VerdictLetTimePassAsync();
        await SqlAsync("UPDATE test_execution SET executed_at = executed_at - interval '1 minute' WHERE executed_at IS NOT NULL");
    }

    /// <summary>The cases of each issue in the release, in the order asked.</summary>
    protected async Task<IReadOnlyList<ReleaseIssueCases>> ReleaseCaseReadsAsync(Guid releaseId, params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var reads = new List<ReleaseIssueCases>();
        foreach (var key in keys)
        {
            reads.Add(await MemberCases.CasesAsync(releaseId, key, Cancellation));
        }

        return reads;
    }

    /// <summary><paramref name="count"/> Done tasks in the Backend release, not yet cut, so cases can be linked first.</summary>
    protected async Task<IReadOnlyList<string>> ReleaseCaseDoneIssuesAsync(int count)
    {
        var keys = new List<string>();
        for (var number = 1; number <= count; number++)
        {
            keys.Add(await VerdictDoneAsync($"Refunds {number}", Payments));
        }

        return keys;
    }

    /// <summary>A Task of the project outside every release.</summary>
    protected Task<string> ReleaseCaseUnreleasedAsync(string title) => FileAsync("Task", title, Payments);

    /// <summary>A Done Sub-task of <paramref name="story"/> in the Backend release.</summary>
    protected async Task<string> ReleaseCaseSubTaskAsync(string story, string title)
    {
        var key = await FileAsync("Sub-task", title, parentKey: story);
        await InAsync(key, Backend);
        await DoneAsync(key);
        return key;
    }

    /// <summary>A Done story in the Backend release.</summary>
    protected async Task<string> ReleaseCaseStoryAsync(string title)
    {
        var key = await FileAsync("Story", title, Payments);
        await InAsync(key, Backend);
        await DoneAsync(key);
        return key;
    }

    /// <summary>The key of a new Task of the company's other project.</summary>
    protected async Task<string> ReleaseCaseOtherTaskAsync(string title)
    {
        var issues = Api.Issues(World.Manager.Token);
        var type = await issues.TypeIdAsync(World.OtherProject, "Task", Cancellation);
        return (await issues.CreateAsync(IssueBodies.New(World.OtherProject, type, title), Cancellation)).Key;
    }

    /// <summary>A person of the company whose only grant is Member of the other project.</summary>
    protected async Task<StackActor> ReleaseCaseOtherProjectMemberAsync()
    {
        var user = await Seed.TrackerMemberAsync(World.Company, "Olga Otherproject", RoleIds.Member, [World.OtherProject], Cancellation);
        return new StackActor(user, await IssuedSessionAsync(user, World.Company));
    }
}
