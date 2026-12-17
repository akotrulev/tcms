namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The corpus of Java's <c>StepSuggestionEndpointTest</c>, in two fresh companies. Banking holds the corpus under test (the
/// triples are the constants of <see cref="StepSuggestionSeeder"/>), <c>Mobile</c> is a sibling project of the same company the
/// engineer holds no grant on, <c>Empty</c> a granted project with no cases, <c>UmbraBanking</c> another client's.
/// </summary>
public sealed record StepSuggestionWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Mobile,
    Guid Empty,
    Guid UmbraBanking,
    Guid Engineer,
    Guid NoGrant,
    Guid Outsider,
    Guid CaseOne);

public sealed class StepSuggestionSeeder(Seed seed)
{
    public const string AAction = "Log in as admin";

    public const string AData = "admin@acme.test";

    public const string AResult = "The dashboard loads";

    public const string BResult = "The audit log opens";

    public const string CAction = "Submit the refund form";

    public const string CResult = "A confirmation appears";

    public const string DAction = "Refund 100% of the payment";

    public const string EAction = "Refund 1000 EUR in full";

    public const string FAction = "the account is overdrawn";

    public const string GAction = "Restore the merchant balance";

    public const string MobileOnlyAction = "Open the mobile app";

    public const string UmbraOnlyAction = "Open the Umbra portal";

    public async Task<StepSuggestionWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "C4OLB", "Online Banking", cancellationToken);
        var mobile = await seed.NamedProjectAsync(acme, "C4MOB", "Mobile App", cancellationToken);
        var empty = await seed.NamedProjectAsync(acme, "C4NEW", "Just Provisioned", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "C4AUO", "Online Banking", cancellationToken);

        var engineer = await seed.AccountAsync($"engineer@{acme:N}.test", "E. Engineer", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "N. Grant", null, cancellationToken);
        var outsider = await seed.AccountAsync($"engineer@{umbra:N}.test", "O. Engineer", null, cancellationToken);
        await seed.MembershipAsync(acme, engineer, "E. Engineer", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(umbra, outsider, "O. Engineer", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, engineer, empty, cancellationToken);
        await seed.ProjectGrantAsync(umbra, RoleIds.TestEngineer, outsider, umbraBanking, cancellationToken);

        var suite = await seed.SuiteAsync(acme, banking, new SuiteRow("C4OLB-S1", 1, "Refunds", "APPROVED"), cancellationToken);
        var mobileSuite = await seed.SuiteAsync(acme, mobile, new SuiteRow("C4MOB-S1", 2, "Refunds", "APPROVED"), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("C4AUO-S1", 1, "Refunds", "APPROVED"), cancellationToken);

        var caseOne = await Case(acme, banking, suite, "C4OLB-1", 1, false, cancellationToken);
        await Step(acme, caseOne, new StepRow(0, null, AAction, AData, AResult), cancellationToken);
        await Step(acme, caseOne, new StepRow(1, null, AAction, AData, AResult), cancellationToken);
        await Step(acme, caseOne, new StepRow(2, null, AAction, AData, AResult), cancellationToken);
        await Step(acme, caseOne, new StepRow(3, null, CAction, null, CResult), cancellationToken);

        var caseTwo = await Case(acme, banking, suite, "C4OLB-2", 2, false, cancellationToken);
        await Step(acme, caseTwo, new StepRow(0, null, AAction, AData, AResult), cancellationToken);
        await Step(acme, caseTwo, new StepRow(1, null, CAction, null, CResult), cancellationToken);

        var caseThree = await Case(acme, banking, suite, "C4OLB-3", 3, false, cancellationToken);
        await Step(acme, caseThree, new StepRow(0, null, AAction, AData, AResult), cancellationToken);
        await Step(acme, caseThree, new StepRow(1, null, AAction, AData, BResult), cancellationToken);

        var caseFour = await Case(acme, banking, suite, "C4OLB-4", 4, false, cancellationToken);
        await Step(acme, caseFour, new StepRow(0, null, DAction), cancellationToken);
        await Step(acme, caseFour, new StepRow(1, null, EAction), cancellationToken);
        await Step(acme, caseFour, new StepRow(2, "GIVEN", FAction), cancellationToken);

        var caseDeleted = await Case(acme, banking, suite, "C4OLB-5", 5, true, cancellationToken);
        await Step(acme, caseDeleted, new StepRow(0, null, AAction, AData, AResult), cancellationToken);
        await Step(acme, caseDeleted, new StepRow(1, null, GAction), cancellationToken);

        var mobileCase = await Case(acme, mobile, mobileSuite, "C4MOB-1", 1, false, cancellationToken);
        await Step(acme, mobileCase, new StepRow(0, null, AAction, AData, AResult), cancellationToken);
        await Step(acme, mobileCase, new StepRow(1, null, MobileOnlyAction), cancellationToken);

        var umbraCase = await Case(umbra, umbraBanking, umbraSuite, "C4AUO-1", 1, false, cancellationToken);
        await Step(umbra, umbraCase, new StepRow(0, null, UmbraOnlyAction), cancellationToken);

        return new StepSuggestionWorld(acme, umbra, banking, mobile, empty, umbraBanking, engineer, noGrant, outsider, caseOne);
    }

    private Task<Guid> Case(Guid company, Guid project, Guid suite, string key, long keySeq, bool deleted, CancellationToken cancellationToken) =>
        seed.CaseAsync(company, project, new CaseRow(key, keySeq, "Case " + key) { SuiteId = suite, Deleted = deleted }, cancellationToken);

    private async Task Step(Guid company, Guid caseId, StepRow row, CancellationToken cancellationToken) =>
        await seed.CaseStepAsync(company, caseId, row, cancellationToken);
}
