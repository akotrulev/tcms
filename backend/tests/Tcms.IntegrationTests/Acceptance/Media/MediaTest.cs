using Microsoft.Extensions.DependencyInjection;
using Tcms.IntegrationTests.Harness;
using Tcms.Storage;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>The base of the plan 035 acceptance tests: a <see cref="MediaWorld"/> of its own for every test.</summary>
public abstract class MediaTest : ApiTest
{
    private MediaWorld? world;
    private MediaFlow? flow;

    protected MediaWorld World => world ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    protected MediaFlow Flow => flow ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    /// <summary>Attachment, link, notice and audit rows as <c>tcms_owner</c> with the company set.</summary>
    protected static MediaProbe MediaRows => new(Suite.OwnerConnectionString);

    /// <summary>The store the shared host writes files to.</summary>
    protected static IAttachmentStore Blobs => Suite.App.Services.GetRequiredService<IAttachmentStore>();

    [SetUp]
    public async Task SeedTheWorld()
    {
        world = await new MediaSeeder(Seed, IssuedSessionAsync, Cancellation).SeedAsync();
        flow = new MediaFlow(Api, Seed, TrackerRows, new RunProbe(Suite.OwnerConnectionString), world, Cancellation);
    }
}
