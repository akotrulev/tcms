using System.Net;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>The steps a sorting test arranges through the API and the probe, over one <see cref="ApplyWorld"/>.</summary>
public sealed class ApplyFlow(
    ApiClient api, Seed seed, ApplyProbe probe, ApplyWorld world, IIdGenerator ids, DateTimeOffset now, CancellationToken cancellationToken)
{
    /// <summary>A Story filed by Mila, with nothing sorted; its key.</summary>
    public Task<string> StoryAsync(string title = "Refunds fail for partial amounts", Guid? projectId = null) =>
        IssueAsync("Story", projectId ?? world.Alpha, new CaseBody().With("title", title));

    public async Task<string> IssueAsync(string typeName, Guid projectId, CaseBody body)
    {
        var issues = api.Issues(world.Mila.Token);
        var typeId = await issues.TypeIdAsync(projectId, typeName, cancellationToken);
        var created = await issues.CreateAsync(body.With("projectId", projectId).With("typeId", typeId), cancellationToken);
        return created.Key;
    }

    /// <summary><paramref name="count"/> Stories, each waiting a minute less long than the one before; keys in waiting order.</summary>
    public async Task<IReadOnlyList<string>> WaitingStoriesAsync(int count, int firstMinute = 0)
    {
        var keys = new List<string>();
        for (var index = 0; index < count; index++)
        {
            keys.Add(await WaitingStoryAsync($"Waiting story {index}", firstMinute + index));
        }

        return keys;
    }

    public async Task<string> WaitingStoryAsync(string title = "Refunds fail for partial amounts", int minute = 0, Guid? projectId = null)
    {
        var key = await StoryAsync(title, projectId);
        await probe.WaitingAsync(key, minute, cancellationToken);
        return key;
    }

    /// <summary>A PATCH by the bearer of <paramref name="token"/>: a session confirms what it writes, a token does not.</summary>
    public Task<Issue> SetAsync(string key, string token, CaseBody body) => api.Issues(token).UpdateAsync(key, body, cancellationToken);

    /// <summary>All four values written by Mila, so all are confirmed.</summary>
    public Task<Issue> ConfirmedByMilaAsync(string key) => SetAsync(
        key,
        world.Mila.Token,
        new CaseBody()
            .With("areaId", world.Payments)
            .With("audienceId", world.Internal)
            .With("stackId", world.Api)
            .With("summary", "Kept by Mila"));

    public async Task<ApplyActor> AssistantOfAsync(ApplyActor owner)
    {
        var issued = await api.Assistants(owner.Token).ConnectAsync(
            new AssistantInput($"bot-{ids.NewId():N}", world.Alpha), HttpStatusCode.Created, cancellationToken);
        return new ApplyActor(issued.Assistant.Id, issued.Secret);
    }

    /// <summary>Puts the issue in a release of status <paramref name="status"/> (<c>CUT</c> or <c>CLOSED</c>) of a stack of its own.</summary>
    public async Task FreezeAsync(string key, string status)
    {
        var stack = await seed.StackRowAsync(world.Company, world.Alpha, $"Frozen {key}", 9, null, cancellationToken);
        var release = status == "CUT"
            ? await seed.CutReleaseRowAsync(world.Company, world.Alpha, stack, "0.9.0", now, cancellationToken)
            : await seed.ClosedReleaseRowAsync(world.Company, world.Alpha, stack, "0.8.0", now, now, cancellationToken);
        await seed.PlaceIssueRowAsync(world.Company, key, stack, release, now, cancellationToken);
    }
}
