using System.Net;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the run-schedule CRUD tests stand on (plan 028 Q5): Acme's <c>Banking</c> with a lead, an engineer and a viewer — the one
/// role without <c>run:create</c> — a <c>Smoke</c> suite with the tag rule <c>smoke</c> and a case in it, and Umbra with its own
/// project, suite and lead. No schedule: a test that needs one creates it, so none reaches the endpoint in its set-up.
/// </summary>
public sealed record ScheduleWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid UmbraBanking,
    Guid Lead,
    Guid Engineer,
    Guid Viewer,
    Guid Outsider,
    Guid SmokeSuite,
    Guid UmbraSuite,
    Guid SmokeCase);

/// <summary>What the firing tests stand on: the schedule's owner, an auditor who reads the trail, and one tagged case.</summary>
public sealed record FiringWorld(Guid Company, Guid Banking, Guid Owner, Guid Auditor, Guid SmokeSuite, Guid SmokeCase);

public sealed class ScheduleSeeder(Seed seed)
{
    public async Task<ScheduleWorld> SeedAsync(
        ApiClient api, Func<Guid, Guid, Task<string>> signIn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(signIn);
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "RSAOLB", "Online Banking", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "RSUOLB", "Online Banking", cancellationToken);
        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, banking, cancellationToken);
        await seed.ProjectDefaultsAsync(umbra, umbraBanking, cancellationToken);

        var lead = await seed.ActiveMemberAsync(acme, "rs-lead", "L. Lead of Acme", cancellationToken);
        var engineer = await seed.ActiveMemberAsync(acme, "rs-eng", "E. Engineer", cancellationToken);
        var viewer = await seed.ActiveMemberAsync(acme, "rs-view", "V. Viewer", cancellationToken);
        var outsider = await seed.ActiveMemberAsync(umbra, "rs-out", "O. Outsider", cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, viewer, banking, cancellationToken); // 034: was Viewer — B2/B3 decide
        await seed.ProjectGrantAsync(umbra, RoleIds.Manager, outsider, umbraBanking, cancellationToken);

        var smoke = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-1", 1, "Smoke", "APPROVED"), cancellationToken);
        await seed.SuiteTagRuleAsync(acme, smoke, "smoke", cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Smoke", "APPROVED"), cancellationToken);
        var smokeCase = await new PlanFlow(api, cancellationToken)
            .CaseAsync(await signIn(lead, acme), banking, smoke, "Sign in with a valid card");
        await seed.CaseTagAsync(acme, smokeCase, "smoke", cancellationToken);

        return new ScheduleWorld(acme, umbra, banking, umbraBanking, lead, engineer, viewer, outsider, smoke, umbraSuite, smokeCase);
    }

    public async Task<FiringWorld> SeedFiringAsync(
        ApiClient api, Func<Guid, Guid, Task<string>> signIn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(signIn);
        var company = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var banking = await seed.NamedProjectAsync(company, "RFAOLB", "Online Banking", cancellationToken);
        await seed.CompanyDefaultsAsync(company, cancellationToken);
        await seed.ProjectDefaultsAsync(company, banking, cancellationToken);

        var owner = await seed.ActiveMemberAsync(company, "rf-owner", "O. Owner", cancellationToken);
        var auditor = await seed.ActiveMemberAsync(company, "rf-auditor", "A. Auditor", cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Manager, owner, banking, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Manager, auditor, banking, cancellationToken);

        var smoke = await seed.SuiteAsync(company, banking, new SuiteRow("TS-1", 1, "Smoke", "APPROVED"), cancellationToken);
        var smokeCase = await new PlanFlow(api, cancellationToken)
            .CaseAsync(await signIn(owner, company), banking, smoke, "Sign in with a valid card");
        await seed.CaseTagAsync(company, smokeCase, "smoke", cancellationToken);

        return new FiringWorld(company, banking, owner, auditor, smoke, smokeCase);
    }

    /// <summary>A run made by a person on the one case, through <c>POST /runs</c>.</summary>
    public static async Task<Guid> HandMadeRunAsync(
        ApiClient api, string session, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(api);
        var run = await api.Runs(session).CreateAsync(
            projectId,
            RunBodies.FromPlan("Made by a person", null).With("caseIds", new[] { caseId }),
            null,
            HttpStatusCode.Created,
            cancellationToken);
        return run.Id;
    }
}
