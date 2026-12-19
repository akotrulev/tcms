namespace Tcms.IntegrationTests.Harness;

/// <summary>Seeds <see cref="CaseLinkWorld"/>, fresh companies every time (plan 029 Q2).</summary>
public sealed class CaseLinkSeeder(Seed seed)
{
    public async Task<CaseLinkWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var tenants = await new DocPageSeeder(seed).SeedAsync(cancellationToken);
        var suite = await seed.SuiteAsync(tenants.Acme, tenants.Banking, new SuiteRow("DCOLB-S1", 1, "Refunds", "APPROVED"), cancellationToken);
        var lockedSuite = await seed.SuiteAsync(tenants.Acme, tenants.Locked, new SuiteRow("DCLCK-S1", 2, "Internal", "APPROVED"), cancellationToken);
        var linked = await seed.CaseAsync(
            tenants.Acme, tenants.Banking, new CaseRow("DCOLB-1", 1, "Case DCOLB-1") { SuiteId = suite, Lifecycle = "APPROVED" }, cancellationToken);
        var other = await seed.CaseAsync(
            tenants.Acme, tenants.Banking, new CaseRow("DCOLB-2", 2, "Case DCOLB-2") { SuiteId = suite, Lifecycle = "APPROVED" }, cancellationToken);
        var sibling = await seed.CaseAsync(
            tenants.Acme, tenants.Locked, new CaseRow("DCLCK-1", 3, "Case DCLCK-1") { SuiteId = lockedSuite, Lifecycle = "APPROVED" }, cancellationToken);
        var deleted = await seed.CaseAsync(
            tenants.Acme,
            tenants.Banking,
            new CaseRow("DCOLB-3", 4, "Case DCOLB-3") { SuiteId = suite, Lifecycle = "APPROVED", Deleted = true },
            cancellationToken);
        return new CaseLinkWorld(tenants, linked, other, sibling, deleted);
    }
}
