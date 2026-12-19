namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of Java's <c>CaseListEndpointTest</c>, as rows: two companies whose cases carry the same display keys, two
/// projects in one company so a sibling exists to leak in from, a soft-deleted case, a live case in a soft-deleted suite, an
/// unfiled case, an unowned one and one owned by somebody who is no longer a member, a literal <c>%</c> in a title, and keys
/// 1–6, 8 and 10 so text and numeric ordering visibly disagree. Rows that tie on priority are written in the opposite order to
/// their key sequence, because Postgres returns a small table in physical order when the sort does not separate two rows.
/// </summary>
public sealed class CaseListSeeder(Seed seed)
{
    public async Task<CaseListWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "CAOLB", "Online Banking", cancellationToken);
        var mobile = await seed.NamedProjectAsync(acme, "CAMOB", "Mobile App", cancellationToken);
        var empty = await seed.NamedProjectAsync(acme, "CANEW", "Just Provisioned", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "CUOLB", "Online Banking", cancellationToken);

        var leadEmail = $"lead@{acme:N}.test";
        var lead = await seed.AccountAsync(leadEmail, "Leonora Lead", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "N. Grant", null, cancellationToken);
        var admin = await seed.AccountAsync($"admin@{acme:N}.test", "A. Admin", null, cancellationToken);
        var outsider = await seed.AccountAsync($"engineer@{umbra:N}.test", "O. Engineer", null, cancellationToken);
        var former = await seed.AccountAsync($"former@{acme:N}.test", "Fenwick Former", null, cancellationToken);
        await seed.MembershipAsync(acme, lead, "L. Lead (Acme)", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, admin, "A. Admin", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(umbra, outsider, "O. Engineer", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestLead, lead, banking, cancellationToken);
        await seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, admin, cancellationToken);
        await seed.ProjectGrantAsync(umbra, RoleIds.TestEngineer, outsider, umbraBanking, cancellationToken);

        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, banking, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, mobile, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, empty, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        await seed.ProjectDefaultsAsync(umbra, umbraBanking, cancellationToken);

        var featurePayments = await seed.FeatureValueAsync(acme, banking, null, "Payments", "Payments", null, 0, false, cancellationToken);
        var featureRefunds = await seed.FeatureValueAsync(acme, banking, featurePayments, "Refunds", "Payments.Refunds", null, 1, false, cancellationToken);
        var featureRetired = await seed.FeatureValueAsync(acme, banking, null, "Legacy", "Legacy", null, 2, true, cancellationToken);

        var payments = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        await seed.SuiteTagRuleAsync(acme, payments, "smoke", cancellationToken);
        var refunds = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-2", 2, "Refunds", "APPROVED"), cancellationToken);
        var partial = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-3", 3, "Partial refunds", "APPROVED"), cancellationToken);
        var checkout = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-4", 4, "Checkout", "APPROVED"), cancellationToken);
        var retiredSuite = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-5", 5, "Retired folder", "APPROVED", Deleted: true), cancellationToken);
        var mobileSuite = await seed.SuiteAsync(acme, mobile, new SuiteRow("TS-6", 6, "Payments", "APPROVED"), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);

        var cases = new Dictionary<string, Guid>
        {
            ["tc1"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-1", 1, "Full refund to card")
                {
                    SuiteId = refunds,
                    Priority = "CRITICAL",
                    Lifecycle = "APPROVED",
                    Automation = "AUTOMATED",
                    OwnerId = lead,
                    CreatedBy = admin,
                },
                cancellationToken),
            ["tc10"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-10", 10, "100% discount path")
                {
                    SuiteId = refunds,
                    Priority = "LOW",
                    Lifecycle = "DEPRECATED",
                    Automation = "NOT_AUTOMATABLE",
                    OwnerId = lead,
                    CreatedBy = admin,
                },
                cancellationToken),
            ["tc2"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-2", 2, "Partial refund rounding")
                {
                    SuiteId = refunds,
                    Priority = "LOW",
                    Lifecycle = "DRAFT",
                    StepFormat = "GHERKIN",
                    OwnerId = lead,
                    CreatedBy = admin,
                },
                cancellationToken),
            ["tc5"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-5", 5, "Guest checkout")
                {
                    SuiteId = checkout,
                    Description = "Issue a refund at the till",
                    OwnerId = lead,
                    CreatedBy = admin,
                },
                cancellationToken),
            ["tc3"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-3", 3, "Refund an expired card")
                {
                    SuiteId = refunds,
                    Lifecycle = "IN_REVIEW",
                    Automation = "TO_BE_AUTOMATED",
                    CreatedBy = lead,
                },
                cancellationToken),
            ["tc4"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-4", 4, "Split refund across two cards")
                {
                    SuiteId = partial,
                    Priority = "HIGH",
                    Lifecycle = "APPROVED",
                    OwnerId = former,
                },
                cancellationToken),
            ["tc6"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-6", 6, "Deleted case") { SuiteId = checkout, Priority = "LOW", OwnerId = lead, CreatedBy = lead, Deleted = true },
                cancellationToken),
            ["tc7"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-7", 7, "Case in a retired folder")
                {
                    SuiteId = retiredSuite,
                    Priority = "HIGH",
                    Lifecycle = "APPROVED",
                    OwnerId = lead,
                    CreatedBy = lead,
                },
                cancellationToken),
            ["tc8"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-8", 8, "Unfiled draft") { OwnerId = lead, CreatedBy = lead },
                cancellationToken),
            ["mob1"] = await seed.CaseAsync(
                acme, mobile,
                new CaseRow("TC-20", 20, "Mobile login")
                {
                    SuiteId = mobileSuite,
                    Priority = "HIGH",
                    Lifecycle = "APPROVED",
                    OwnerId = lead,
                    CreatedBy = lead,
                },
                cancellationToken),
            ["umb1"] = await seed.CaseAsync(
                umbra, umbraBanking,
                new CaseRow("TC-1", 1, "Full refund to card")
                {
                    SuiteId = umbraSuite,
                    Priority = "CRITICAL",
                    Lifecycle = "APPROVED",
                    Automation = "AUTOMATED",
                },
                cancellationToken),
        };

        await seed.CaseClassifiedAsync(acme, cases["tc1"], featurePayments, cancellationToken);
        await seed.CaseClassifiedAsync(acme, cases["tc1"], featureRefunds, cancellationToken);
        await seed.CaseClassifiedAsync(acme, cases["tc2"], featurePayments, cancellationToken);
        await seed.CaseClassifiedAsync(acme, cases["tc3"], featureRefunds, cancellationToken);
        await seed.CaseClassifiedAsync(acme, cases["tc5"], featureRetired, cancellationToken);
        await seed.CaseClassifiedByNameAsync(acme, cases["tc1"], "test_type", "Functional", cancellationToken);
        await seed.CaseClassifiedByNameAsync(acme, cases["tc1"], "test_level", "API", cancellationToken);
        await seed.CaseTagAsync(acme, cases["tc1"], "smoke", cancellationToken);
        await seed.CaseTagAsync(acme, cases["tc1"], "regression", cancellationToken);
        await seed.CaseTagAsync(acme, cases["tc5"], "smoke", cancellationToken);
        await seed.CaseTagAsync(acme, cases["tc8"], "smoke", cancellationToken);

        return new CaseListWorld(
            acme, umbra, banking, mobile, empty, umbraBanking, lead, noGrant, admin, outsider, former, leadEmail,
            payments, refunds, partial, checkout, retiredSuite, featurePayments, featureRefunds, featureRetired, cases);
    }
}
