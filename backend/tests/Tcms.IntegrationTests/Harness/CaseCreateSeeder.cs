namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The ids of the world <see cref="CaseCreateSeeder"/> wrote: two companies, Acme's three projects (<c>Banking</c> granted to the
/// lead, the engineer and the viewer, <c>Mobile</c> to the lead, <c>Locked</c> to nobody) and Umbra's one, the five people, and
/// the suites each project's cases are filed in.
/// </summary>
public sealed record CaseCreateWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Mobile,
    Guid Locked,
    Guid UmbraBanking,
    Guid Lead,
    Guid Engineer,
    Guid Viewer,
    Guid NoGrant,
    Guid Outsider,
    Guid Payments,
    Guid Refunds,
    Guid MobileSuite,
    Guid LockedSuite,
    Guid UmbraSuite,
    Guid ExistingStep);

/// <summary>
/// The fixture of Java's <c>CaseCreateEndpointTest</c>, in two fresh companies per test: a key counter that starts at 1 and
/// has never been moved, which is what the literal <c>TC-1</c> assertions stand on. Two rows every test needs and none may
/// count, both in the Mobile project so a count over Banking needs no subtracting: a soft-deleted case whose automation key
/// stays reserved, and a live case owning a step no create may adopt. Their keys sit far above the counter.
/// </summary>
public sealed class CaseCreateSeeder(Seed seed)
{
    /// <summary>The automation key the retired case still reserves — the unique index does not exclude deleted rows.</summary>
    public const string TakenAutomationKey = "com.example.retired.RefundIT#gone";

    public async Task<CaseCreateWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "CAOLB", "Online Banking", cancellationToken);
        var mobile = await seed.NamedProjectAsync(acme, "CAMOB", "Mobile App", cancellationToken);
        var locked = await seed.NamedProjectAsync(acme, "CALCK", "Internal Tools", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "CUOLB", "Online Banking", cancellationToken);

        var lead = await seed.AccountAsync($"lead@{acme:N}.test", "L. Lead", null, cancellationToken);
        var engineer = await seed.AccountAsync($"eng@{acme:N}.test", "E. Engineer", null, cancellationToken);
        var viewer = await seed.AccountAsync($"viewer@{acme:N}.test", "V. Viewer", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "N. Grant", null, cancellationToken);
        var outsider = await seed.AccountAsync($"out@{umbra:N}.test", "O. Outsider", null, cancellationToken);
        await seed.MembershipAsync(acme, lead, "L. Lead of Acme", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, engineer, "E. Engineer", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, viewer, "V. Viewer", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(umbra, outsider, "O. Outsider", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, mobile, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, viewer, banking, cancellationToken); // 034: was Viewer — B2/B3 decide
        await seed.ProjectGrantAsync(umbra, RoleIds.Member, outsider, umbraBanking, cancellationToken);

        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        foreach (var project in new[] { banking, mobile, locked })
        {
            await seed.ProjectDefaultsAsync(acme, project, cancellationToken);
        }

        await seed.ProjectDefaultsAsync(umbra, umbraBanking, cancellationToken);

        var payments = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var refunds = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-2", 2, "Refunds", "APPROVED"), cancellationToken);
        var mobileSuite = await seed.SuiteAsync(acme, mobile, new SuiteRow("TS-3", 3, "Login", "APPROVED"), cancellationToken);
        var lockedSuite = await seed.SuiteAsync(acme, locked, new SuiteRow("TS-4", 4, "Internal", "APPROVED"), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);

        await seed.CaseAsync(
            acme, mobile,
            new CaseRow("TC-900", 900, "Retired runner")
            {
                SuiteId = mobileSuite,
                Lifecycle = "APPROVED",
                Automation = "AUTOMATED",
                AutomationKey = TakenAutomationKey,
                Deleted = true,
            },
            cancellationToken);
        var owner = await seed.CaseAsync(
            acme, mobile, new CaseRow("TC-901", 901, "Owns a step") { SuiteId = mobileSuite, Lifecycle = "APPROVED" }, cancellationToken);
        var existingStep = await seed.CaseStepAsync(acme, owner, new StepRow(0, null, "Someone else's step"), cancellationToken);

        return new CaseCreateWorld(
            acme, umbra, banking, mobile, locked, umbraBanking, lead, engineer, viewer, noGrant, outsider, payments, refunds, mobileSuite,
            lockedSuite, umbraSuite, existingStep);
    }
}
