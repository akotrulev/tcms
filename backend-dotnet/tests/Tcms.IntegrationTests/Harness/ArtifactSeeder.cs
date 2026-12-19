namespace Tcms.IntegrationTests.Harness;

/// <summary>Seeds <see cref="ArtifactWorld"/>, fresh companies every time (plan 029 Q2).</summary>
public sealed class ArtifactSeeder(Seed seed)
{
    public async Task<ArtifactWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var tenants = await new DocPageSeeder(seed).SeedAsync(cancellationToken);
        var plan = await seed.PlanAsync(tenants.Acme, tenants.Banking, new PlanRow("TP-1", 1, "Release 1"), cancellationToken);
        var secondPlan = await seed.PlanAsync(tenants.Acme, tenants.Banking, new PlanRow("TP-2", 2, "Release 2"), cancellationToken);
        var foreignPlan = await seed.PlanAsync(tenants.Acme, tenants.Locked, new PlanRow("TP-3", 3, "Internal Release 1"), cancellationToken);
        return new ArtifactWorld(tenants, plan, secondPlan, foreignPlan);
    }
}
