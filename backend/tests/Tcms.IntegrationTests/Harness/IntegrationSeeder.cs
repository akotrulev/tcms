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
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, payments, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, viewer, banking, cancellationToken); // 034: was Viewer. A Member too, who holds no project:settings.
        await seed.ProjectGrantAsync(umbra, RoleIds.Manager, outsider, umbraBanking, cancellationToken);

        return new IntegrationWorld(acme, umbra, banking, payments, umbraBanking, lead, engineer, viewer, outsider);
    }
}
