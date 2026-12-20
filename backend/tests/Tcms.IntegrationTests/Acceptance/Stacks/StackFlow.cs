using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>A stack and its open release, as a test names them.</summary>
public sealed record StackIds(Guid Stack, Guid Release);

/// <summary>
/// Arranges what a test stands on without the operation under test (plan 036 Q1): stacks and releases written past the API, issues filed
/// through it as the Manager and then placed in a stack and a release by SQL, and cases with an automation key.
/// </summary>
public sealed class StackFlow(
    ApiClient api, Seed seed, StackProbe stacks, StacksWorld world, DateTimeOffset now, CancellationToken cancellationToken)
{
    private Guid? suite;

    /// <summary>An active stack called <paramref name="name"/> at the end of the order, with an open release of <paramref name="version"/>.</summary>
    public async Task<StackIds> StackAsync(string name, string version = "1.0.0", DateOnly? targetDate = null, bool inOtherProject = false)
    {
        var project = inOtherProject ? world.OtherProject : world.Project;
        var position = (int)await stacks.StackCountAsync(world.Company, project, cancellationToken);
        var stack = await seed.StackRowAsync(world.Company, project, name, position, null, cancellationToken);
        var release = await seed.OpenReleaseRowAsync(world.Company, project, stack, version, targetDate, cancellationToken);
        return new StackIds(stack, release);
    }

    /// <summary>A stack archived a day ago, holding no release.</summary>
    public async Task<Guid> ArchivedStackAsync(string name)
    {
        var position = (int)await stacks.StackCountAsync(world.Company, world.Project, cancellationToken);
        return await seed.StackRowAsync(world.Company, world.Project, name, position, now.AddDays(-1), cancellationToken);
    }

    /// <summary>An issue of <paramref name="typeName"/> filed through the API as the Manager, in the project, with no stack.</summary>
    public async Task<string> IssueAsync(string typeName, string title, string? parentKey = null)
    {
        var issues = api.Issues(world.Manager.Token);
        var typeId = await issues.TypeIdAsync(world.Project, typeName, cancellationToken);
        var body = IssueBodies.New(world.Project, typeId, title);
        var issue = await issues.CreateAsync(parentKey is null ? body : body.With("parentKey", parentKey), cancellationToken);
        return issue.Key;
    }

    public Task<string> StoryAsync(string title) => IssueAsync("Story", title);

    /// <summary>
    /// The body of a new issue of <paramref name="typeName"/>; a Sub-task, which a parent story must hold, gets a story filed for it first.
    /// </summary>
    public async Task<CaseBody> BodyAsync(string typeName, string title)
    {
        var issues = api.Issues(world.Manager.Token);
        var body = IssueBodies.New(world.Project, await issues.TypeIdAsync(world.Project, typeName, cancellationToken), title);
        return typeName == "Sub-task" ? body.With("parentKey", await StoryAsync($"Parent of {title}")) : body;
    }

    /// <summary>A story carrying <paramref name="stack"/> and in no release.</summary>
    public async Task<string> TaggedStoryAsync(string title, Guid stack)
    {
        var key = await StoryAsync(title);
        await seed.PlaceIssueRowAsync(world.Company, key, stack, null, null, cancellationToken);
        return key;
    }

    /// <summary>A story of <paramref name="of"/> targeting its open release.</summary>
    public async Task<string> TargetingStoryAsync(string title, StackIds of)
    {
        var key = await StoryAsync(title);
        await seed.PlaceIssueRowAsync(world.Company, key, of.Stack, of.Release, null, cancellationToken);
        return key;
    }

    /// <summary>A story of <paramref name="of"/> whose work is in its open release.</summary>
    public async Task<string> IncludedStoryAsync(string title, StackIds of)
    {
        var key = await StoryAsync(title);
        await seed.PlaceIssueRowAsync(world.Company, key, of.Stack, of.Release, now, cancellationToken);
        return key;
    }

    /// <summary>The issue placed in <paramref name="release"/> of <paramref name="stack"/>, as a cut or closed release holds it.</summary>
    public Task PlaceAsync(string key, Guid stack, Guid release, DateTimeOffset? includedAt) =>
        seed.PlaceIssueRowAsync(world.Company, key, stack, release, includedAt, cancellationToken);

    /// <summary>An automated case keyed <paramref name="automationKey"/>, filed through the API as the Manager.</summary>
    public async Task<Guid> CaseAsync(string title, string automationKey)
    {
        suite ??= await seed.SuiteAsync(world.Company, world.Project, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var body = CaseBody.NewCase(title, suite.Value).With("automationStatus", "AUTOMATED").With("automationKey", automationKey);
        TestCase created = await api.Cases(world.Manager.Token).CreateJsonAsync(
            world.Project, body, null, HttpStatusCode.Created, cancellationToken);
        return created.Id;
    }

    /// <summary>A code repository of the project, naming <paramref name="stack"/> when given.</summary>
    public Task<Guid> RepositoryAsync(string name, Guid? stack = null) =>
        seed.RepositoryRowAsync(world.Company, world.Project, name, stack, cancellationToken);
}
