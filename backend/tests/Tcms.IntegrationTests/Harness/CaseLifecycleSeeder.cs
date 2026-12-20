namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The people, projects and suites the case lifecycle classes share (plan 027 Q4): two fresh companies; Acme's
/// <c>Banking</c> project, granted to the lead (Manager), the engineer and the colleague (Members), the reader (Automation Service), the
/// robot (Automation Service) and the admin (Company Admin, and Member on the project too), its <c>Locked</c> project,
/// granted to nobody, and Umbra's one, where the outsider is a Manager; the no-grant member holds nothing. Banking has the suites
/// <c>Payments</c> and <c>Refunds</c>, Locked and Umbra one each (all four ids are empty when a class asks for none, as the
/// feature import's does: its Java fixture counts suites). Each class adds the cases its Java fixture wrote.
/// </summary>
public sealed record CaseLifecycleWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Locked,
    Guid UmbraBanking,
    Guid Lead,
    Guid Engineer,
    Guid Colleague,
    Guid Reader,
    Guid NoGrant,
    Guid Robot,
    Guid Admin,
    Guid Outsider,
    Guid Payments,
    Guid Refunds,
    Guid LockedSuite,
    Guid UmbraSuite);

public sealed class CaseLifecycleSeeder(Seed seed)
{
    public Task<CaseLifecycleWorld> SeedAsync(string projectKeyPrefix, CancellationToken cancellationToken) =>
        BuildAsync(projectKeyPrefix, true, cancellationToken);

    /// <summary>The same companies, people and grants with no suite at all (every suite id of the world is empty).</summary>
    public Task<CaseLifecycleWorld> SeedWithoutSuitesAsync(string projectKeyPrefix, CancellationToken cancellationToken) =>
        BuildAsync(projectKeyPrefix, false, cancellationToken);

    private async Task<CaseLifecycleWorld> BuildAsync(string projectKeyPrefix, bool withSuites, CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, projectKeyPrefix + "OLB", "Online Banking", cancellationToken);
        var locked = await seed.NamedProjectAsync(acme, projectKeyPrefix + "LCK", "Internal Tools", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, projectKeyPrefix + "UOL", "Online Banking", cancellationToken);

        var lead = await seed.AccountAsync($"lead@{acme:N}.test", "L. Lead", null, cancellationToken);
        var engineer = await seed.AccountAsync($"eng@{acme:N}.test", "E. Engineer", null, cancellationToken);
        var colleague = await seed.AccountAsync($"colleague@{acme:N}.test", "C. Colleague", null, cancellationToken);
        var reader = await seed.AccountAsync($"reader@{acme:N}.test", "R. Reader", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "N. Grant", null, cancellationToken);
        var robot = await seed.AccountAsync($"ci@{acme:N}.test", "CI Runner", null, cancellationToken);
        var admin = await seed.AccountAsync($"admin@{acme:N}.test", "A. Admin", null, cancellationToken);
        var outsider = await seed.AccountAsync($"out@{umbra:N}.test", "O. Outsider", null, cancellationToken);
        await seed.MembershipAsync(acme, lead, "L. Lead", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, engineer, "E. Engineer", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, colleague, "C. Colleague", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, reader, "R. Reader", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, robot, "CI Runner", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, admin, "A. Admin", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(umbra, outsider, "O. Outsider", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, colleague, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.AutomationService, reader, banking, cancellationToken); // 034: was Viewer. Automation Service: the only project grant left that reads without contributing.
        await seed.ProjectGrantAsync(acme, RoleIds.AutomationService, robot, banking, cancellationToken);
        await seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, admin, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, admin, banking, cancellationToken);
        await seed.ProjectGrantAsync(umbra, RoleIds.Manager, outsider, umbraBanking, cancellationToken);

        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, banking, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, locked, cancellationToken);
        await seed.ProjectDefaultsAsync(umbra, umbraBanking, cancellationToken);

        var payments = withSuites ? await seed.SuiteAsync(acme, banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken) : Guid.Empty;
        var refunds = withSuites ? await seed.SuiteAsync(acme, banking, new SuiteRow("TS-2", 2, "Refunds", "APPROVED"), cancellationToken) : Guid.Empty;
        var lockedSuite = withSuites ? await seed.SuiteAsync(acme, locked, new SuiteRow("TS-3", 3, "Internal", "APPROVED"), cancellationToken) : Guid.Empty;
        var umbraSuite = withSuites ? await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken) : Guid.Empty;

        return new CaseLifecycleWorld(
            acme, umbra, banking, locked, umbraBanking, lead, engineer, colleague, reader, noGrant, robot, admin, outsider, payments, refunds,
            lockedSuite, umbraSuite);
    }
}
