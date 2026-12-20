namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The people and projects the plan classes share (plan 028 Q1): two fresh companies; Acme's <c>Banking</c> project,
/// granted to the lead (Manager), the engineer (Member) and the reader (Automation Service), its <c>Mobile</c> project, granted to the
/// lead only, and Umbra's <c>Banking</c>, where the outsider is a Manager; the no-grant member holds nothing. Fresh
/// companies start their plan counters at 1, which is what the Java fixtures reset between tests.
/// </summary>
public sealed record PlanWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Mobile,
    Guid UmbraBanking,
    Guid Lead,
    Guid Engineer,
    Guid Reader,
    Guid NoGrant,
    Guid Outsider);

/// <summary>Flat suites for the create and clone classes; <c>Spare</c> is a second Banking suite beside Payments and Refunds.</summary>
public sealed record PlanSuites(Guid Payments, Guid Refunds, Guid Spare, Guid Mobile, Guid Umbra);

/// <summary>
/// The edit class's content: two Banking suites and a Mobile one, a case in Payments, one in Mobile, and one filed under
/// Login and tagged <c>checkout</c>, which only a tag arm reaches.
/// </summary>
public sealed record PlanContent(Guid Payments, Guid Login, Guid MobileSuite, Guid PaymentsCase, Guid MobileCase, Guid TaggedCase);

public sealed class PlanSeeder(Seed seed)
{
    public async Task<PlanWorld> SeedAsync(string projectKeyPrefix, CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, projectKeyPrefix + "OLB", "Online Banking", cancellationToken);
        var mobile = await seed.NamedProjectAsync(acme, projectKeyPrefix + "MOB", "Mobile App", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, projectKeyPrefix + "UOL", "Online Banking", cancellationToken);
        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, banking, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, mobile, cancellationToken);
        await seed.ProjectDefaultsAsync(umbra, umbraBanking, cancellationToken);

        var lead = await seed.ActiveMemberAsync(acme, "pl-lead", "L. Lead of Acme", cancellationToken);
        var engineer = await seed.ActiveMemberAsync(acme, "pl-engineer", "E. Engineer", cancellationToken);
        var reader = await seed.ActiveMemberAsync(acme, "pl-reader", "R. Reader", cancellationToken);
        var noGrant = await seed.ActiveMemberAsync(acme, "pl-nogrant", "N. Grant", cancellationToken);
        var outsider = await seed.ActiveMemberAsync(umbra, "pl-outsider", "O. Outsider", cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, mobile, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.AutomationService, reader, banking, cancellationToken); // 034: was Viewer. Automation Service: the only project grant left that reads without contributing.
        await seed.ProjectGrantAsync(umbra, RoleIds.Manager, outsider, umbraBanking, cancellationToken);

        return new PlanWorld(acme, umbra, banking, mobile, umbraBanking, lead, engineer, reader, noGrant, outsider);
    }

    public async Task<PlanSuites> SuitesAsync(PlanWorld world, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        var payments = await seed.SuiteAsync(world.Acme, world.Banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var refunds = await seed.SuiteAsync(world.Acme, world.Banking, new SuiteRow("TS-2", 2, "Refunds", "APPROVED"), cancellationToken);
        var spare = await seed.SuiteAsync(world.Acme, world.Banking, new SuiteRow("TS-3", 3, "Spare", "APPROVED"), cancellationToken);
        var mobile = await seed.SuiteAsync(world.Acme, world.Mobile, new SuiteRow("TS-4", 4, "Mobile", "APPROVED"), cancellationToken);
        var umbra = await seed.SuiteAsync(world.Umbra, world.UmbraBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        return new PlanSuites(payments, refunds, spare, mobile, umbra);
    }

    public async Task<PlanContent> ContentAsync(PlanWorld world, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        var payments = await seed.SuiteAsync(world.Acme, world.Banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var login = await seed.SuiteAsync(world.Acme, world.Banking, new SuiteRow("TS-2", 2, "Login", "APPROVED"), cancellationToken);
        var mobileSuite = await seed.SuiteAsync(world.Acme, world.Mobile, new SuiteRow("TS-3", 3, "Android", "APPROVED"), cancellationToken);
        var paymentsCase = await seed.KeyedCaseAsync(world.Acme, world.Banking, payments, "TC-1", 1, "Refund", cancellationToken);
        var mobileCase = await seed.KeyedCaseAsync(world.Acme, world.Mobile, mobileSuite, "TC-2", 2, "Push", cancellationToken);
        var taggedCase = await seed.KeyedCaseAsync(world.Acme, world.Banking, login, "TC-3", 3, "Checkout", cancellationToken);
        await seed.CaseTagAsync(world.Acme, taggedCase, "checkout", cancellationToken);
        return new PlanContent(payments, login, mobileSuite, paymentsCase, mobileCase, taggedCase);
    }
}
