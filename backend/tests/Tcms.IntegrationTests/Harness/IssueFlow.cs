using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Issues of one project filed and moved through the endpoints, as the bearer of the client's token (plan 030 Q1): the walks the
/// Java tests spelled out one move at a time. Status ids are read from the database by name.
/// </summary>
public sealed class IssueFlow(IssueClient issues, TrackerProbe rows, Guid companyId, Guid projectId, CancellationToken cancellationToken)
{
    /// <summary>
    /// The moves from <c>New</c> to <c>Ready to deploy</c> — the whole line short of the deploy step (021 §2.3). Spelled out because
    /// the walk is itself an assertion: every pair has to be a row of the seeded workflow.
    /// </summary>
    private static readonly string[] ToReadyToDeploy =
        ["Refining", "Ready to develop", "In progress", "In review", "Ready for test", "In test", "Ready to deploy"];

    /// <summary>A create body for the type called <paramref name="typeName"/>; the caller adds what else it needs.</summary>
    public async Task<CaseBody> BodyAsync(string typeName, string title) =>
        IssueBodies.New(projectId, await rows.TypeIdAsync(companyId, projectId, typeName, cancellationToken), title);

    /// <summary>Files an issue of <paramref name="typeName"/>, under <paramref name="parentKey"/> when given, and answers its key.</summary>
    public async Task<string> FiledAsync(string typeName, string title, string? parentKey = null)
    {
        var body = await BodyAsync(typeName, title);
        return (await issues.CreateAsync(parentKey is null ? body : body.With("parentKey", parentKey), cancellationToken)).Key;
    }

    /// <summary>The names of the moves the issue offers this caller.</summary>
    public async Task<IReadOnlyList<string>> AllowedAsync(string key) =>
        (await issues.GetAsync(key, cancellationToken)).AllowedTransitions.Select(status => status.Name).ToList();

    public async Task<IReadOnlyList<Guid>> WatcherIdsAsync(string key) =>
        (await issues.GetAsync(key, cancellationToken)).Watchers.Select(watcher => watcher.Id).ToList();

    public Task<Guid> StatusIdAsync(string name) => rows.StatusIdAsync(companyId, projectId, name, cancellationToken);

    /// <summary>One move to the status called <paramref name="statusName"/>; it must be accepted.</summary>
    public async Task<Issue> MoveAsync(string key, string statusName) =>
        await issues.TransitionAsync(key, await StatusIdAsync(statusName), cancellationToken);

    /// <summary>The moves of <paramref name="statusNames"/> in order, each of which must be accepted.</summary>
    public async Task MoveThroughAsync(string key, params string[] statusNames)
    {
        ArgumentNullException.ThrowIfNull(statusNames);
        foreach (var statusName in statusNames)
        {
            await MoveAsync(key, statusName);
        }
    }

    public Task WalkToReadyToDeployAsync(string key) => MoveThroughAsync(key, ToReadyToDeploy);

    public Task WalkToDoneAsync(string key) => MoveThroughAsync(key, [.. ToReadyToDeploy, "Done"]);

    /// <summary><paramref name="count"/> issues of <paramref name="typeId"/>, titled <c>&lt;title&gt; 0</c> onward.</summary>
    public async Task FileAsync(Guid typeId, string title, int count)
    {
        foreach (var index in Enumerable.Range(0, count))
        {
            await issues.CreateAsync(IssueBodies.New(projectId, typeId, $"{title} {index}"), cancellationToken);
        }
    }
}
