using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>The base of the plan 036 acceptance tests: a <see cref="StacksWorld"/> of its own for every test.</summary>
public abstract class StacksTest : ApiTest
{
    private StacksWorld? world;
    private StackFlow? flow;

    protected StacksWorld World => world ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    protected StackFlow Flow => flow ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    /// <summary>Stack, release and placement rows as <c>tcms_owner</c> with the company set.</summary>
    protected static StackProbe StackRows => new(Suite.OwnerConnectionString);

    /// <summary>The Manager's session on the stack operations.</summary>
    protected StackClient ManagerStacks => Api.Stacks(World.Manager.Token);

    /// <summary>The seeded actor called <paramref name="name"/>: <c>Manager</c>, <c>Member</c>, <c>ManagerAssistant</c>, <c>MemberAssistant</c>, <c>Ci</c>, <c>NoGrant</c> or <c>Outsider</c>.</summary>
    protected StackActor Actor(string name) => name switch
    {
        "Manager" => World.Manager,
        "Member" => World.Member,
        "ManagerAssistant" => World.ManagerAssistant,
        "MemberAssistant" => World.MemberAssistant,
        "Ci" => World.Ci,
        "NoGrant" => World.NoGrant,
        "Outsider" => World.Outsider,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such actor in the world."),
    };

    [SetUp]
    public async Task SeedTheWorld()
    {
        world = await new StacksSeeder(Seed, StackRows, Api, IssuedSessionAsync, Cancellation).SeedAsync();
        flow = new StackFlow(Api, Seed, StackRows, world, TargetNow, Cancellation);
    }
}
