namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The bulk-assignment class's people (plan 028 Q2): Acme's project <c>Atlas</c> with its suite <c>Payments</c>; the lead (Test
/// Lead there), five active members in the order a coordinator would type them, an onlooker on Automation Service (reads, cannot assign) and
/// an invitee who never accepted; and a stranger who is an active member of Rival and of nothing in Acme.
/// </summary>
public sealed record BulkAssignWorld(
    Guid Acme,
    Guid Atlas,
    Guid Payments,
    Guid Lead,
    Guid Ana,
    Guid Ben,
    Guid Cho,
    Guid Dev,
    Guid Eve,
    Guid Stranger,
    Guid Invitee,
    Guid Onlooker);

public sealed class BulkAssignSeeder(Seed seed)
{
    public async Task<BulkAssignWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var rival = await seed.NamedCompanyAsync("Rival", cancellationToken);
        var atlas = await seed.NamedProjectAsync(acme, "BAATL", "Atlas", cancellationToken);
        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, atlas, cancellationToken);
        var payments = await seed.SuiteAsync(acme, atlas, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);

        var lead = await seed.ActiveMemberAsync(acme, "ba-lead", "L. Lead of Acme", cancellationToken);
        var ana = await seed.ActiveMemberAsync(acme, "ba-ana", "A. Ana", cancellationToken);
        var ben = await seed.ActiveMemberAsync(acme, "ba-ben", "B. Ben", cancellationToken);
        var cho = await seed.ActiveMemberAsync(acme, "ba-cho", "C. Cho", cancellationToken);
        var dev = await seed.ActiveMemberAsync(acme, "ba-dev", "D. Dev", cancellationToken);
        var eve = await seed.ActiveMemberAsync(acme, "ba-eve", "E. Eve", cancellationToken);
        var onlooker = await seed.ActiveMemberAsync(acme, "ba-onlooker", "O. Onlooker", cancellationToken);
        var invitee = await seed.LabelledAccountAsync("ba-invitee", cancellationToken);
        await seed.MembershipAsync(acme, invitee, "I. Invitee", MembershipState.Invited, cancellationToken);
        var stranger = await seed.ActiveMemberAsync(rival, "ba-stranger", "S. Stranger of Rival", cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, atlas, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.AutomationService, onlooker, atlas, cancellationToken); // 034: was Viewer. Automation Service: the only project grant left that reads without contributing.

        return new BulkAssignWorld(acme, atlas, payments, lead, ana, ben, cho, dev, eve, stranger, invitee, onlooker);
    }
}
