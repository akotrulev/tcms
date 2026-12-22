using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>The base of the sorting acceptance tests: an <see cref="ApplyWorld"/> of its own for every test.</summary>
public abstract class ApplyTest : ApiTest
{
    private ApplyWorld? world;
    private ApplyProbe? probe;
    private ApplyFlow? flow;

    protected ApplyWorld World => world ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    protected ApplyProbe Probe => probe ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    protected ApplyFlow Flow => flow ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    /// <summary>Mila's session on the sorting operations: a Member holds <c>issue:write</c> and <c>project:contribute</c>.</summary>
    protected ApplyClient Sorting => new(Api, World.Mila.Token);

    protected ApplyClient ManagerSorting => new(Api, World.Mara.Token);

    protected IssueClient Issues => Api.Issues(World.Mila.Token);

    protected Task<Issue> ReadAsync(string key) => Issues.GetAsync(key, Cancellation);

    protected Task<ClassificationDimension> AreasAsync() =>
        Api.Classification(World.Mara.Token).DimensionAsync(World.Alpha, "area", Cancellation);

    [SetUp]
    public async Task SeedTheWorld()
    {
        world = await new ApplySeeder(Seed, Api, IssuedSessionAsync, Cancellation).SeedAsync();
        probe = new ApplyProbe(Suite.SuperuserConnectionString, world.Company);
        flow = new ApplyFlow(Api, Seed, probe, world, Ids, TargetNow, Cancellation);
    }
}
