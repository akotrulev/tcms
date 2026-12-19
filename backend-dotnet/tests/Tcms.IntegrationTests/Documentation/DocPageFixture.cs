using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

/// <summary>
/// What every nested fixture of <see cref="DocPageEndpointTests"/> stands on: <see cref="DocPageSeeder"/>'s two fresh companies and a
/// session for each persona from <c>POST /auth/login</c>. Fresh companies replace the Java's per-test table and counter resets, so
/// <c>DOC-1</c> is each test's first page. Pages are created by the test that needs them.
/// </summary>
[Category("BothBackends")]
public abstract class DocPageFixture : BothBackendsTest
{
    protected DocPageWorld World { get; private set; } = null!;

    protected string Lead { get; private set; } = string.Empty;

    protected string Engineer { get; private set; } = string.Empty;

    protected string Viewer { get; private set; } = string.Empty;

    protected string NoGrant { get; private set; } = string.Empty;

    /// <summary>Umbra's Test Lead.</summary>
    protected string Outsider { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedThePeople()
    {
        World = await new DocPageSeeder(Seed).SeedAsync(Cancellation);
        Lead = await SessionTokenProvider.SignInAsync(World.Lead, Api, Cancellation);
        Engineer = await SessionTokenProvider.SignInAsync(World.Engineer, Api, Cancellation);
        Viewer = await SessionTokenProvider.SignInAsync(World.Viewer, Api, Cancellation);
        NoGrant = await SessionTokenProvider.SignInAsync(World.NoGrant, Api, Cancellation);
        Outsider = await SessionTokenProvider.SignInAsync(World.Outsider, Api, Cancellation);
    }
}
