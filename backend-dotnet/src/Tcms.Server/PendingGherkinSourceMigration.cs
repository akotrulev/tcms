namespace Tcms.Server;

/// <summary>Stands in until plan 033 B1 ports the resolution.</summary>
internal sealed class PendingGherkinSourceMigration : IGherkinSourceMigration
{
    public Task<GherkinSourceResolution> ResolveAsync(string slug, string actorEmail, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B1");
}
