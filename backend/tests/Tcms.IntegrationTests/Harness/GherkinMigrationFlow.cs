using Microsoft.Extensions.DependencyInjection;
using Tcms.Repository.Features;
using Tcms.Server;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Everything the verb does short of exiting, against the run's .NET host (the Java test's <c>run</c>): the arguments are
/// resolved by <see cref="IGherkinSourceMigration"/>, then <c>GherkinBackfill</c> runs in that company's scope.
/// </summary>
internal sealed class GherkinMigrationFlow(TcmsAppFactory app)
{
    public async Task<GherkinSourceResolution> ResolveAsync(string slug, string actorEmail, CancellationToken cancellationToken)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IGherkinSourceMigration>()
            .ResolveAsync(slug, actorEmail, cancellationToken);
    }

    public async Task<GherkinBackfillReport> RunAsync(GherkinMigrationWorld world, bool dryRun, CancellationToken cancellationToken)
    {
        var resolution = await ResolveAsync(world.AcmeSlug, world.ActorEmail, cancellationToken);
        Assert.That(resolution, Is.TypeOf<GherkinSourceResolution.Ready>(), resolution.Message);
        var ready = (GherkinSourceResolution.Ready)resolution;

        await using var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(ready.CompanyId);
        return await scope.ServiceProvider.GetRequiredService<GherkinBackfill>()
            .RunAsync(ready.ActorUserId, dryRun, cancellationToken);
    }
}
