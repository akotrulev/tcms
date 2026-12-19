namespace Tcms.Server.Seeding;

/// <summary>The project content is plan 033 B3's; B3 deletes this class and registers the real one.</summary>
public sealed class PendingDemoProjectSeeder : IDemoProjectSeeder
{
    public Task SeedAsync(
        DemoCast cast,
        DemoSeedPlan.ProjectSpec spec,
        Guid projectId,
        bool force,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken) => throw new NotImplementedException("B3");
}
