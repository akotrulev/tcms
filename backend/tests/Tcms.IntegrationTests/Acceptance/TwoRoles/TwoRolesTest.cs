using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>The base of the plan 034 acceptance tests: a <see cref="TwoRolesWorld"/> of its own for every test.</summary>
public abstract class TwoRolesTest : ApiTest
{
    private TwoRolesWorld? world;
    private AlphaContent? content;

    protected TwoRolesWorld World => world ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    protected AlphaContent Content => content ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    protected TwoRolesSeeder People => new(Seed, IssuedSessionAsync, Cancellation);

    [SetUp]
    public async Task SeedTheWorld()
    {
        world = await People.SeedAsync();
        content = new AlphaContent(Seed, Api, world, Cancellation);
    }
}
