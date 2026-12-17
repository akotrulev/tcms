namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of Java's <c>CaseSearchTest</c>. Three Acme projects, the caller granted on one: seven live cases match
/// <c>refund</c>, two of them in the granted project, so every wrong answer is a different number — 2 is right, 7 is the
/// company-wide leak, 8 counts the soft-deleted row, 3 is a per-project loop that forgot a grant. <c>TC-1</c>, which sorts
/// first of all seven, is in a project the caller was not granted. Keys are allocated from one company counter, so they
/// interleave across projects. Every filed case is filed; <c>TC-8</c> is unfiled and <c>TC-9</c> sits in a soft-deleted suite.
/// </summary>
public sealed class CaseSearchSeeder(Seed seed)
{
    public async Task<CaseSearchWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var granted = await seed.NamedProjectAsync(acme, "CSGRA", "Granted Product", cancellationToken);
        var ungranted = await seed.NamedProjectAsync(acme, "CSUNG", "Ungranted Product", cancellationToken);
        var shadow = await seed.NamedProjectAsync(acme, "CSSHA", "Shadow Product", cancellationToken);
        var umbraOne = await seed.NamedProjectAsync(umbra, "CSUMB", "Umbra Product", cancellationToken);

        var seeker = await seed.AccountAsync($"seeker@{acme:N}.test", "S. Seeker", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "N. Grant", null, cancellationToken);
        var admin = await seed.AccountAsync($"admin@{acme:N}.test", "A. Admin", null, cancellationToken);
        var outsider = await seed.AccountAsync($"out@{umbra:N}.test", "O. Outsider", null, cancellationToken);
        await seed.MembershipAsync(acme, seeker, "S. Seeker (Acme)", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, admin, "A. Admin", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(umbra, outsider, "O. Outsider", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestLead, seeker, granted, cancellationToken);
        await seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, admin, cancellationToken);
        await seed.ProjectGrantAsync(umbra, RoleIds.TestEngineer, outsider, umbraOne, cancellationToken);

        var grantedSuite = await seed.SuiteAsync(acme, granted, new SuiteRow("S-1", 1, "Refunds", "APPROVED"), cancellationToken);
        var ungrantedSuite = await seed.SuiteAsync(acme, ungranted, new SuiteRow("S-2", 2, "Refunds", "APPROVED"), cancellationToken);
        var shadowSuite = await seed.SuiteAsync(acme, shadow, new SuiteRow("S-3", 3, "Refunds", "APPROVED"), cancellationToken);
        var retiredSuite = await seed.SuiteAsync(acme, granted, new SuiteRow("S-4", 4, "Retired", "APPROVED", Deleted: true), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraOne, new SuiteRow("S-1", 1, "Refunds", "APPROVED"), cancellationToken);

        await FiledAsync(acme, shadow, shadowSuite, "TC-1", 1, "Refund the whole order", null, false, cancellationToken);
        await FiledAsync(acme, granted, grantedSuite, "TC-2", 2, "Partial refund of a shipped order", seeker, false, cancellationToken);
        await FiledAsync(acme, ungranted, ungrantedSuite, "TC-3", 3, "Refund a cancelled order", seeker, false, cancellationToken);
        await FiledAsync(acme, ungranted, ungrantedSuite, "TC-4", 4, "Refund to store credit", null, false, cancellationToken);
        await FiledAsync(acme, granted, grantedSuite, "TC-5", 5, "Refund reversal", null, false, cancellationToken);
        await FiledAsync(acme, ungranted, ungrantedSuite, "TC-6", 6, "Refund audit trail", null, false, cancellationToken);
        await FiledAsync(acme, ungranted, ungrantedSuite, "TC-7", 7, "Bulk refund", null, false, cancellationToken);
        await FiledAsync(acme, granted, null, "TC-8", 8, "An unfiled draft", null, false, cancellationToken);
        await FiledAsync(acme, granted, retiredSuite, "TC-9", 9, "A rebate from a retired folder", null, false, cancellationToken);
        await FiledAsync(acme, granted, grantedSuite, "TC-10", 10, "Refund (deleted)", null, true, cancellationToken);
        await FiledAsync(acme, granted, grantedSuite, "TC-11", 11, "Shipping", null, false, cancellationToken);
        await FiledAsync(umbra, umbraOne, umbraSuite, "TC-1", 1, "Refund the whole order", null, false, cancellationToken);

        return new CaseSearchWorld(acme, umbra, granted, ungranted, shadow, umbraOne, seeker, noGrant, admin, outsider);
    }

    private Task FiledAsync(
        Guid company, Guid project, Guid? suite, string key, long keySeq, string title, Guid? owner, bool deleted, CancellationToken cancellationToken) =>
        seed.CaseAsync(
            company,
            project,
            new CaseRow(key, keySeq, title) { SuiteId = suite, Lifecycle = "APPROVED", OwnerId = owner, Deleted = deleted },
            cancellationToken);
}
