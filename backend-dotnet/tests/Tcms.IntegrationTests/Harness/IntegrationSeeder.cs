namespace Tcms.IntegrationTests.Harness;

/// <summary>Seeds <see cref="IntegrationWorld"/>.</summary>
public sealed class IntegrationSeeder(Seed seed)
{
    public async Task<IntegrationWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "IGOLB", "Online Banking", cancellationToken);
        var payments = await seed.NamedProjectAsync(acme, "IGPAY", "Payments", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "IGUMB", "Online Banking", cancellationToken);

        var lead = await seed.ActiveMemberAsync(acme, "integration-lead", "L. Lead", cancellationToken);
        var engineer = await seed.ActiveMemberAsync(acme, "integration-engineer", "E. Engineer", cancellationToken);
        var viewer = await seed.ActiveMemberAsync(acme, "integration-viewer", "V. Viewer", cancellationToken);
        var outsider = await seed.ActiveMemberAsync(umbra, "integration-outsider", "O. Outsider", cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestLead, lead, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestLead, lead, payments, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Viewer, viewer, banking, cancellationToken);
        await seed.ProjectGrantAsync(umbra, RoleIds.TestLead, outsider, umbraBanking, cancellationToken);

        return new IntegrationWorld(acme, umbra, banking, payments, umbraBanking, lead, engineer, viewer, outsider);
    }
}
