namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of Java's <c>TagEndpointTest</c>. Banking holds three live cases and a soft-deleted one: <c>smoke</c> and
/// <c>checkout</c> on two live cases each (so they tie), <c>regression</c> on one, and the deleted case carries <c>smoke</c> (a
/// careless count reads 3) and <c>retired</c>, which no live case carries. Mobile is the same company and not granted: it
/// carries <c>checkout</c> too and a tag of its own. Umbra carries one more. <c>case_tag</c> has a <c>company_id</c> and no
/// <c>project_id</c>, so only the join to the case keeps a sibling project's tags out.
/// </summary>
public sealed class TagSeeder(Seed seed)
{
    public async Task<TagWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "6COLB", "Online Banking", cancellationToken);
        var mobile = await seed.NamedProjectAsync(acme, "6CMOB", "Mobile App", cancellationToken);
        var empty = await seed.NamedProjectAsync(acme, "6CNEW", "Just Provisioned", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "6CAUO", "Online Banking", cancellationToken);

        var engineer = await seed.AccountAsync($"engineer@{acme:N}.test", "engineer", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "nogrant", null, cancellationToken);
        var outsider = await seed.AccountAsync($"engineer@{umbra:N}.test", "outsider", null, cancellationToken);
        await seed.MembershipAsync(acme, engineer, "E. Engineer", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(umbra, outsider, "O. Engineer", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, engineer, empty, cancellationToken);
        await seed.ProjectGrantAsync(umbra, RoleIds.TestEngineer, outsider, umbraBanking, cancellationToken);

        var suite = await seed.SuiteAsync(acme, banking, new SuiteRow("6COLB-S1", 1, "Suite 6COLB-S1", "DRAFT"), cancellationToken);
        var mobileSuite = await seed.SuiteAsync(acme, mobile, new SuiteRow("6CMOB-S1", 2, "Suite 6CMOB-S1", "DRAFT"), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("6CAUO-S1", 1, "Suite 6CAUO-S1", "DRAFT"), cancellationToken);

        var one = await seed.CaseAsync(acme, banking, new CaseRow("6COLB-1", 1, "Case 6COLB-1") { SuiteId = suite }, cancellationToken);
        await seed.CaseTagAsync(acme, one, "smoke", cancellationToken);
        await seed.CaseTagAsync(acme, one, "checkout", cancellationToken);
        var two = await seed.CaseAsync(acme, banking, new CaseRow("6COLB-2", 2, "Case 6COLB-2") { SuiteId = suite }, cancellationToken);
        await seed.CaseTagAsync(acme, two, "smoke", cancellationToken);
        await seed.CaseTagAsync(acme, two, "checkout", cancellationToken);
        var three = await seed.CaseAsync(acme, banking, new CaseRow("6COLB-3", 3, "Case 6COLB-3") { SuiteId = suite }, cancellationToken);
        await seed.CaseTagAsync(acme, three, "regression", cancellationToken);
        var deleted = await seed.CaseAsync(acme, banking, new CaseRow("6COLB-4", 4, "Case 6COLB-4") { SuiteId = suite, Deleted = true }, cancellationToken);
        await seed.CaseTagAsync(acme, deleted, "smoke", cancellationToken);
        await seed.CaseTagAsync(acme, deleted, "retired", cancellationToken);

        var mobileCase = await seed.CaseAsync(acme, mobile, new CaseRow("6CMOB-1", 1, "Case 6CMOB-1") { SuiteId = mobileSuite }, cancellationToken);
        await seed.CaseTagAsync(acme, mobileCase, "checkout", cancellationToken);
        await seed.CaseTagAsync(acme, mobileCase, "mobile-only", cancellationToken);

        var umbraCase = await seed.CaseAsync(umbra, umbraBanking, new CaseRow("6CAUO-1", 1, "Case 6CAUO-1") { SuiteId = umbraSuite }, cancellationToken);
        await seed.CaseTagAsync(umbra, umbraCase, "umbra-only", cancellationToken);

        return new TagWorld(acme, umbra, banking, mobile, empty, umbraBanking, engineer, noGrant, outsider);
    }
}
