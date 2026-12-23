using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// Plan 043's <see cref="VerdictTest"/> (stack <c>Backend</c> with its open release <c>2.4.0</c>) with a second Member. TD2's cases
/// (<c>docs/test-cases/049-what-happened.md</c>) read so here: <c>Mara</c> is <see cref="StacksWorld.Manager"/>, <c>Milo</c> is
/// <see cref="StacksWorld.Member"/> and <c>Nora</c> is <see cref="Nora"/>. The area <c>Payments</c> is the cases' own; their
/// <c>Accounts</c> is <c>Checkout</c>. The harness clock stands still, so an instant a list is ordered by is written by SQL.
/// </summary>
public abstract class ReleaseNeedsTest : VerdictTest
{
    private StackActor? nora;

    protected StackActor Nora => nora ?? throw new InvalidOperationException("The second Member is not seeded.");

    [SetUp]
    public async Task SeedNoraAsync()
    {
        var id = await Seed.TrackerMemberAsync(
            World.Company, "Nora Tester", RoleIds.Member, [World.Project, World.OtherProject], Cancellation);
        nora = new StackActor(id, await IssuedSessionAsync(id, World.Company));
    }

    protected Task<NeedsYou> ReleaseReadAsync(StackActor actor, Guid? projectId = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new ReleaseNeedsClient(Api, actor.Token).GetAsync(projectId, Cancellation);
    }

    /// <summary>A Done task of <c>Payments</c> for each title, which the Manager then cuts into <c>2.4.0</c>; their keys, as titled.</summary>
    protected async Task<IReadOnlyList<string>> ReleaseCutAsync(params string[] titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        var keys = new List<string>();
        foreach (var title in titles)
        {
            keys.Add(await VerdictDoneAsync(title, Payments));
        }

        await CutAsync(Release);
        return keys;
    }

    /// <summary>A second stack of the project with one Done task in its open release, which is not cut.</summary>
    protected async Task<(StackIds Stack, string Key)> ReleaseStackAsync(string name, string version, string title)
    {
        var stack = await Flow.StackAsync(name, version);
        var key = await TaskInAsync(stack, title, Search);
        await DoneAsync(key);
        return (stack, key);
    }

    protected Task ReleaseAssignAsync(string key, Guid userId) =>
        Api.Issues(World.Manager.Token).UpdateAsync(key, new CaseBody().With("assigneeId", userId), Cancellation);

    /// <summary>The first part of <paramref name="areaId"/> in <c>2.4.0</c> is owned by <paramref name="ownerId"/>, or by nobody.</summary>
    protected Task ReleaseOwnAsync(Guid areaId, Guid? ownerId) =>
        new AreaClient(Api, World.Manager.Token).SetAreaAsync(Release, AreaBodies.Area(areaId, 1, ownerId, null), Cancellation);

    /// <summary>An open task of <paramref name="projectId"/> in no release, filed by <paramref name="actor"/>.</summary>
    protected async Task<string> ReleaseFileAsync(StackActor actor, Guid projectId, string title, string? summary = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var issues = Api.Issues(actor.Token);
        var body = IssueBodies.New(projectId, await issues.TypeIdAsync(projectId, "Task", Cancellation), title);
        if (summary is not null)
        {
            body.With("summary", summary);
        }

        return (await issues.CreateAsync(body, Cancellation)).Key;
    }

    protected Task<Issue> ReleaseBlockAsync(string key, StackActor? actor = null) =>
        Api.Issues((actor ?? World.Manager).Token).BlockAsync(key, "Waiting on the bank's test account", Cancellation);

    /// <summary>The Member records a failed verdict on <paramref name="key"/> in <c>2.4.0</c>.</summary>
    protected Task<ReleaseIssue> ReleaseFailAsync(string key) =>
        MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed("The total is wrong."), Cancellation);

    /// <summary>The Member records a pass over whatever verdict <paramref name="key"/> reads now, if any.</summary>
    protected async Task<ReleaseIssue> ReleasePassAsync(string key) =>
        await MemberVerdicts.RecordAsync(
            Release, key, VerdictBodies.Passed((await VerdictRowAsync(key)).Verdict?.Id), Cancellation);

    /// <summary>The block of <paramref name="key"/> began at <paramref name="at"/>.</summary>
    protected Task ReleaseBlockedAtAsync(string key, DateTimeOffset at) =>
        SqlAsync("UPDATE issue SET blocked_at = @at WHERE issue_key = @key", ("at", at), ("key", key));

    /// <summary>The verdicts of <paramref name="key"/> were recorded at <paramref name="at"/>.</summary>
    protected async Task ReleaseJudgedAtAsync(string key, DateTimeOffset at) =>
        await SqlAsync(
            "UPDATE release_check SET created_at = @at WHERE issue_id = @issue", ("at", at), ("issue", await VerdictIssueIdAsync(key)));

    /// <summary>The Manager marks a release in production, naming the keys that have not passed.</summary>
    protected Task ReleaseShipAsync(Guid releaseId, params string[] unpassedKeys) =>
        new StepClient(Api, World.Manager.Token).MarkAsync(releaseId, StepBodies.Step(unpassedKeys), Cancellation);

    protected Task ReleaseSmokeAsync(Guid releaseId) =>
        new StepClient(Api, World.Manager.Token).SmokeAsync(releaseId, StepBodies.Smoke("PASS"), Cancellation);

    protected Task ReleaseCloseAsync(Guid releaseId, params string[] unpassedKeys) =>
        new StepClient(Api, World.Manager.Token).CloseAsync(releaseId, StepBodies.Step(unpassedKeys), Cancellation);

    /// <summary>
    /// A project of Acme whose one issue is blocked and assigned to Milo, who no longer holds a role on it. Returns the project and the
    /// issue's key.
    /// </summary>
    protected async Task<(Guid Project, string Key)> ReleaseHiddenProjectAsync()
    {
        var project = await Seed.TrackerProjectAsync(World.Company, "HID", "Hidden", Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Manager.Id, project, Cancellation);
        var grant = await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, World.Member.Id, project, Cancellation);
        var key = await ReleaseFileAsync(World.Manager, project, "Hidden card");
        await ReleaseAssignAsync(key, World.Member.Id);
        await ReleaseBlockAsync(key);
        await Seed.DeleteGrantAsync(World.Company, grant, Cancellation);
        return (project, key);
    }

    /// <summary>An archived project whose one issue is blocked and assigned to Milo, who holds a role on it.</summary>
    protected async Task<(Guid Project, string Key)> ReleaseArchivedProjectAsync()
    {
        var project = await Seed.TrackerProjectAsync(World.Company, "ARC", "Archived", Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Manager.Id, project, Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, World.Member.Id, project, Cancellation);
        var key = await ReleaseFileAsync(World.Manager, project, "Archived card");
        await ReleaseAssignAsync(key, World.Member.Id);
        await ReleaseBlockAsync(key);
        await ReleaseArchiveAsync(project);
        return (project, key);
    }

    protected Task ReleaseArchiveAsync(Guid projectId) =>
        Api.Projects(World.Manager.Token).ArchiveAsync(projectId, new ProjectArchiveInput(true), HttpStatusCode.OK, Cancellation);

    /// <summary>
    /// A project id Milo may not ask for: <c>ungranted</c>, <c>archived</c>, <c>foreign</c> (Umbra's) or <c>unknown</c> (nobody's).
    /// </summary>
    protected async Task<Guid> ReleaseUnreadableAsync(string which) => which switch
    {
        "ungranted" => (await ReleaseHiddenProjectAsync()).Project,
        "archived" => (await ReleaseArchivedProjectAsync()).Project,
        "foreign" => World.UmbraProject,
        "unknown" => Ids.NewId(),
        _ => throw new ArgumentOutOfRangeException(nameof(which), which, "No such project."),
    };

    /// <summary>A token of Milo's on no one project, holding the Member role.</summary>
    protected async Task<StackActor> ReleasePersonalTokenAsync()
    {
        var secret = SecretMint.ApiToken();
        await Seed.ApiTokenAsync(World.Company, World.Member.Id, RoleIds.Member, secret, null, Cancellation);
        return new StackActor(World.Member.Id, secret.Secret);
    }
}
