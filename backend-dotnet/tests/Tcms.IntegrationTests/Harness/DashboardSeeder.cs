namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of Java's <c>DashboardEndpointTest</c> as rows (plan 027 Q7): two companies with identically keyed cases; a soft-deleted case and a live case
/// inside a soft-deleted suite, both of which must be absent from every count; two owners and an unowned case; cases in one and two features; one of every
/// automation status; and cases created and edited on known days inside and outside the thirty-day window. Every case stays at <c>DRAFT</c>, as in the product.
/// </summary>
/// <remarks>
/// Days are counted back from <paramref name="today"/> at noon UTC, so a bucket assertion cannot pass or fail on the boundary between two days while the
/// test happens to run near one. <paramref name="today"/> is the target's own clock: the host's fixed one under .NET, the machine's under Java.
/// </remarks>
public sealed class DashboardSeeder(Seed seed)
{
    public async Task<DashboardWorld> SeedAsync(DateTimeOffset today, CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "DAOLB", "Online Banking", cancellationToken);
        var mobile = await seed.NamedProjectAsync(acme, "DAMOB", "Mobile App", cancellationToken);
        var empty = await seed.NamedProjectAsync(acme, "DANEW", "Just Provisioned", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "DUOLB", "Online Banking", cancellationToken);

        var lead = await seed.AccountAsync($"lead@{acme:N}.test", "Leonora Lead", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "N. Grant", null, cancellationToken);
        var admin = await seed.AccountAsync($"admin@{acme:N}.test", "A. Admin", null, cancellationToken);
        var ana = await seed.AccountAsync($"ana@{acme:N}.test", "Ana Author", null, cancellationToken);
        await seed.MembershipAsync(acme, lead, "L. Lead (Acme)", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, admin, "A. Admin", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, ana, "Ana Author (Acme)", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestLead, lead, banking, cancellationToken);
        await seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, admin, cancellationToken);

        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, banking, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, mobile, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, empty, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        await seed.ProjectDefaultsAsync(umbra, umbraBanking, cancellationToken);

        var featurePayments = await seed.FeatureValueAsync(acme, banking, null, "Payments", "Payments", null, 0, false, cancellationToken);
        var featureRefunds = await seed.FeatureValueAsync(acme, banking, featurePayments, "Refunds", "Payments.Refunds", null, 1, false, cancellationToken);

        var payments = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var checkout = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-2", 2, "Checkout", "APPROVED"), cancellationToken);
        var retired = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-3", 3, "Retired", "APPROVED", Deleted: true), cancellationToken);
        var mobileSuite = await seed.SuiteAsync(acme, mobile, new SuiteRow("TS-4", 4, "Payments", "APPROVED"), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);

        var cases = new Dictionary<string, Guid>
        {
            ["tc1"] = await Case(acme, banking, "TC-1", 1, "Full refund to card", payments, "AUTOMATED", lead, 3, today, cancellationToken),
            ["tc2"] = await Case(acme, banking, "TC-2", 2, "Partial refund rounding", payments, "MANUAL", lead, 3, today, cancellationToken),
            ["tc3"] = await Case(acme, banking, "TC-3", 3, "Refund an expired card", payments, "TO_BE_AUTOMATED", null, 0, today, cancellationToken),
            ["tc4"] = await Case(acme, banking, "TC-4", 4, "Guest checkout", checkout, "NOT_AUTOMATABLE", ana, 10, today, cancellationToken),
            ["tc5"] = await Case(acme, banking, "TC-5", 5, "Split payment", checkout, "MANUAL", lead, 10, today, cancellationToken),
            ["tc6"] = await Case(acme, banking, "TC-6", 6, "Deleted case", checkout, "MANUAL", lead, 5, today, cancellationToken, deleted: true),
            ["tc7"] = await Case(acme, banking, "TC-7", 7, "Case in a retired folder", retired, "MANUAL", lead, 5, today, cancellationToken),
            ["tc8"] = await Case(acme, banking, "TC-8", 8, "Ancient case", payments, "MANUAL", lead, 40, today, cancellationToken),
            ["mob1"] = await Case(acme, mobile, "TC-20", 20, "Mobile login", mobileSuite, "MANUAL", lead, 0, today, cancellationToken),
            ["umb1"] = await Case(umbra, umbraBanking, "TC-1", 1, "Full refund to card", umbraSuite, "AUTOMATED", null, 0, today, cancellationToken),
        };

        foreach (var marker in new[] { "tc1", "tc2", "tc3", "tc4", "tc5", "tc6", "tc7", "tc8" })
        {
            await seed.CaseVersionAsync(acme, cases[marker], new VersionRow(1, null, null, false, DayAt(today, 3)), cancellationToken);
        }

        await seed.CaseVersionAsync(acme, cases["tc1"], new VersionRow(2, null, null, false, DayAt(today, 2)), cancellationToken);
        await seed.CaseVersionAsync(acme, cases["tc6"], new VersionRow(2, null, null, false, DayAt(today, 2)), cancellationToken);

        await seed.CaseClassifiedAsync(acme, cases["tc1"], featurePayments, cancellationToken);
        await seed.CaseClassifiedAsync(acme, cases["tc1"], featureRefunds, cancellationToken);
        await seed.CaseClassifiedAsync(acme, cases["tc2"], featurePayments, cancellationToken);
        await seed.CaseClassifiedByNameAsync(acme, cases["tc1"], "test_type", "Functional", cancellationToken);
        await seed.CaseClassifiedByNameAsync(acme, cases["tc1"], "test_level", "API", cancellationToken);

        return new DashboardWorld(acme, umbra, banking, mobile, empty, umbraBanking, lead, noGrant, admin, ana, featurePayments, featureRefunds, cases, DateOnly.FromDateTime(today.UtcDateTime));
    }

    private static DateTimeOffset DayAt(DateTimeOffset today, int daysAgo) =>
        new DateTimeOffset(today.UtcDateTime.Date.AddDays(-daysAgo), TimeSpan.Zero).AddHours(12);

    private async Task<Guid> Case(
        Guid company,
        Guid project,
        string key,
        long keySeq,
        string title,
        Guid suite,
        string automation,
        Guid? owner,
        int createdDaysAgo,
        DateTimeOffset today,
        CancellationToken cancellationToken,
        bool deleted = false)
    {
        var id = await seed.CaseAsync(
            company,
            project,
            new CaseRow(key, keySeq, title) { SuiteId = suite, Automation = automation, OwnerId = owner, Deleted = deleted },
            cancellationToken);
        await seed.CaseCreatedAtAsync(company, id, createdDaysAgo == 0 ? today : DayAt(today, createdDaysAgo), cancellationToken);
        return id;
    }
}
