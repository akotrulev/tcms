using System.Security.Cryptography;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Seeds <see cref="DocPageWorld"/> and what each documentation test class adds to it, fresh companies every time.</summary>
public sealed class DocPageSeeder(Seed seed)
{
    public async Task<DocPageWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        var banking = await ProjectAsync(acme, "DCOLB", "Online Banking", cancellationToken);
        var locked = await ProjectAsync(acme, "DCLCK", "Internal Tools", cancellationToken);
        var umbraBanking = await ProjectAsync(umbra, "DCUMB", "Online Banking", cancellationToken);

        var lead = await MemberAsync(acme, "doc-lead", "L. Lead", cancellationToken);
        var engineer = await MemberAsync(acme, "doc-eng", "E. Engineer", cancellationToken);
        var reader = await MemberAsync(acme, "doc-read", "R. Reader", cancellationToken);
        var noGrant = await MemberAsync(acme, "doc-nogrant", "N. Grant", cancellationToken);
        var outsider = await MemberAsync(umbra, "doc-out", "O. Outsider", cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead.UserId, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, engineer.UserId, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.AutomationService, reader.UserId, banking, cancellationToken); // 034: was Viewer. Automation Service: the only project grant left that reads without contributing.
        await seed.ProjectGrantAsync(umbra, RoleIds.Manager, outsider.UserId, umbraBanking, cancellationToken);

        return new DocPageWorld(acme, umbra, banking, locked, umbraBanking, lead, engineer, reader, noGrant, outsider);
    }

    /// <summary>An ACTIVE account with a password of its own and an ACTIVE membership of <paramref name="companyId"/>.</summary>
    public async Task<SeededAccount> MemberAsync(Guid companyId, string label, string displayName, CancellationToken cancellationToken)
    {
        var email = $"{label}@{companyId:N}.test";
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var userId = await seed.AccountAsync(email, displayName, password, cancellationToken);
        await seed.MembershipAsync(companyId, userId, displayName, MembershipState.Active, cancellationToken);
        return new SeededAccount(companyId, userId, email, password);
    }

    /// <summary>
    /// Lead becomes a Test Lead in Umbra too. Called after Lead has signed in, so the session stays Acme's: sign-in picks the company
    /// itself and a second membership would leave which one to chance.
    /// </summary>
    public async Task JoinUmbraAsync(DocPageWorld world, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        await seed.MembershipAsync(world.Umbra, world.Lead.UserId, "L. Lead", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(world.Umbra, RoleIds.Manager, world.Lead.UserId, world.UmbraBanking, cancellationToken);
    }

    public async Task<CoverageCases> CoverageAsync(DocPageWorld world, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        var suite = await seed.SuiteAsync(world.Acme, world.Banking, new SuiteRow("DCTS-1", 1, "Refunds", "APPROVED"), cancellationToken);
        var lockedSuite = await seed.SuiteAsync(world.Acme, world.Locked, new SuiteRow("DCTS-2", 2, "Internal", "APPROVED"), cancellationToken);

        var passing = await CoverageCaseAsync(world, world.Banking, suite, 1, false, cancellationToken);
        var failing = await CoverageCaseAsync(world, world.Banking, suite, 2, false, cancellationToken);
        var blocked = await CoverageCaseAsync(world, world.Banking, suite, 3, false, cancellationToken);
        var unexecuted = await CoverageCaseAsync(world, world.Banking, suite, 4, false, cancellationToken);
        var deleted = await CoverageCaseAsync(world, world.Banking, suite, 5, true, cancellationToken);
        var sibling = await CoverageCaseAsync(world, world.Locked, lockedSuite, 6, false, cancellationToken);

        await seed.CaseHealthResultAsync(world.Acme, world.Banking, passing, "PASSED", cancellationToken);
        await seed.CaseHealthResultAsync(world.Acme, world.Banking, failing, "FAILED", cancellationToken);
        await seed.CaseHealthResultAsync(world.Acme, world.Banking, blocked, "BLOCKED", cancellationToken);
        await seed.CaseHealthResultAsync(world.Acme, world.Banking, deleted, "PASSED", cancellationToken);
        await seed.CaseHealthResultAsync(world.Acme, world.Locked, sibling, "PASSED", cancellationToken);

        return new CoverageCases(suite, passing, failing, blocked, unexecuted, deleted, sibling);
    }

    /// <summary>The plan document's catalogue; Locked is its sibling project, where Engineer is granted too, so a refusal there is about the row.</summary>
    public async Task<PlanDocumentCatalogue> PlanDocumentAsync(DocPageWorld world, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        await seed.ProjectGrantAsync(world.Acme, RoleIds.Member, world.Engineer.UserId, world.Locked, cancellationToken);
        var plan = await seed.PlanAsync(world.Acme, world.Banking, new PlanRow("TP-1", 1, "Release 24.1"), cancellationToken);
        var siblingPlan = await seed.PlanAsync(world.Acme, world.Locked, new PlanRow("TP-2", 2, "Payments 24.1"), cancellationToken);
        var otherPlan = await seed.PlanAsync(world.Acme, world.Banking, new PlanRow("TP-3", 3, "Release 24.2"), cancellationToken);
        var suite = await seed.SuiteAsync(world.Acme, world.Banking, new SuiteRow("DCOLB-S1", 1, "Sign in", "DRAFT"), cancellationToken);
        var siblingSuite = await seed.SuiteAsync(world.Acme, world.Locked, new SuiteRow("DCLCK-S1", 2, "Cards", "DRAFT"), cancellationToken);
        var signIn = await seed.CaseAsync(
            world.Acme, world.Banking, new CaseRow("DCOLB-C1", 1, "Sign in with a valid password") { SuiteId = suite }, cancellationToken);
        var card = await seed.CaseAsync(
            world.Acme, world.Locked, new CaseRow("DCLCK-C1", 2, "Pay with a valid card") { SuiteId = siblingSuite }, cancellationToken);
        return new PlanDocumentCatalogue(plan, siblingPlan, otherPlan, signIn, card);
    }

    private Task<Guid> CoverageCaseAsync(
        DocPageWorld world, Guid projectId, Guid suiteId, long number, bool deleted, CancellationToken cancellationToken) =>
        seed.CaseAsync(
            world.Acme,
            projectId,
            new CaseRow($"DCTC-{number}", number, $"Case DCTC-{number}") { SuiteId = suiteId, Lifecycle = "APPROVED", Deleted = deleted },
            cancellationToken);

    private async Task<Guid> ProjectAsync(Guid companyId, string key, string name, CancellationToken cancellationToken)
    {
        var project = await seed.NamedProjectAsync(companyId, key, name, cancellationToken);
        await seed.ProjectDefaultsAsync(companyId, project, cancellationToken);
        return project;
    }
}
