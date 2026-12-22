using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The base of Q1's tests: plan 041's <see cref="CutTest"/> with stack <c>Backend</c> and its open release <c>2.4.0</c>. A test files its
/// issues, moves them to Done and has the Manager cut the release through <c>cutRelease</c>.
/// </summary>
public abstract class VerdictTest : CutTest
{
    private StackIds? backend;

    protected StackIds Backend => backend ?? throw new InvalidOperationException("The stack is not seeded; SeedTheBackendStackAsync has not run.");

    protected Guid Release => Backend.Release;

    protected VerdictClient MemberVerdicts => VerdictsAs(World.Member);

    protected VerdictClient ManagerVerdicts => VerdictsAs(World.Manager);

    [SetUp]
    public async Task SeedTheBackendStackAsync()
    {
        backend = await Flow.StackAsync("Backend", "2.4.0");
    }

    protected VerdictClient VerdictsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new VerdictClient(Api, actor.Token);
    }

    /// <summary>A Done task in the Backend stack's open release.</summary>
    protected async Task<string> VerdictDoneAsync(string title, Guid? area = null)
    {
        var key = await TaskInAsync(Backend, title, area);
        await DoneAsync(key);
        return key;
    }

    /// <summary><paramref name="count"/> Done tasks in the Backend release, which the Manager then cuts.</summary>
    protected async Task<IReadOnlyList<string>> VerdictCutAsync(int count)
    {
        var keys = new List<string>();
        for (var number = 1; number <= count; number++)
        {
            keys.Add(await VerdictDoneAsync($"Refunds {number}", Payments));
        }

        await CutAsync(Release);
        return keys;
    }

    protected async Task<ReleaseIssue> VerdictRowAsync(string key) => Row(await ContentsAsync(Release), key);

    protected Task<IReadOnlyList<TestVerdict>> VerdictHistoryAsync(string key) => ManagerVerdicts.HistoryAsync(Release, key, Cancellation);

    /// <summary>The name of the status the issue is in now.</summary>
    protected async Task<string> VerdictStatusAsync(string key) =>
        (await Api.Issues(World.Member.Token).GetAsync(key, Cancellation)).Status.Name;

    /// <summary>The Member moves the issue by hand to the status holding <paramref name="role"/>.</summary>
    protected async Task VerdictMoveAsync(string key, IssueStatusRole role)
    {
        var workflow = await Api.Workflows(World.Manager.Token).GetAsync(World.Project, Cancellation);
        await Api.Issues(World.Member.Token).TransitionAsync(key, workflow.Statuses.Single(status => status.Role == role).Id, Cancellation);
    }

    /// <summary>
    /// A minute passes for what testing compares (test plan 043 §8): the harness clock stands still and is shared, so the checks and the
    /// issues' status times move back together instead. What was equal stays equal, and what happens next is later.
    /// </summary>
    protected async Task VerdictLetTimePassAsync()
    {
        await SqlAsync("UPDATE release_check SET created_at = created_at - interval '1 minute', moved_at = moved_at - interval '1 minute'");
        await SqlAsync("UPDATE issue SET status_entered_at = status_entered_at - interval '1 minute', done_at = done_at - interval '1 minute'");
    }

    /// <summary>A draft of the eleven bytes <c>hello world</c>, uploaded by <paramref name="actor"/>, in this project unless told otherwise.</summary>
    protected async Task<Guid> VerdictDraftAsync(StackActor actor, string filename, string contentType, Guid? projectId = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var draft = await Api.Uploads(actor.Token).DraftAsync(
            projectId ?? World.Project, filename, contentType, Encoding.UTF8.GetBytes("hello world"), Cancellation);
        return draft.Id;
    }

    protected Task<Guid> VerdictIssueIdAsync(string key) => TrackerRows.IssueIdAsync(World.Company, key, Cancellation);

    /// <summary>The company's audit rows recorded as <paramref name="action"/> about <paramref name="targetId"/>.</summary>
    protected async Task<IReadOnlyList<AuditRow>> VerdictRecordsAboutAsync(string action, Guid targetId) =>
        (await Access.AuditRowsAsync(World.Company, action, Cancellation)).Where(row => row.TargetIds.Contains(targetId)).ToList();
}
