namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Stages the Java <c>ReportEndpointTest</c> fixture (plan 031 Q3) with fresh ids per test. Reading, building and downloading
/// a report all cost <c>project:contribute</c> (034), so a Member holds them all and Automation Service none.
/// </summary>
public sealed class ReportEndpointSeeder(Seed seed)
{
    public async Task<ReportEndpointWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        var project = await ProjectAsync(acme, "REONE", "Online Banking", cancellationToken);
        var sibling = await ProjectAsync(acme, "RETWO", "Mobile App", cancellationToken);
        var umbraProject = await seed.NamedProjectAsync(umbra, "REUMB", "Umbra Product", cancellationToken);

        // Run keys are unique per company, not per project, so the sibling's is TR-2.
        var run = await seed.RunAsync(acme, project, new RunRow("TR-1", 1) { Name = "Release 5.0 regression" }, cancellationToken);
        var siblingRun = await seed.RunAsync(acme, sibling, new RunRow("TR-2", 2) { Name = "Mobile smoke" }, cancellationToken);

        var lead = await MemberAsync(acme, "lead", "Leonora Lead", "L. Lead", cancellationToken);
        var member = await MemberAsync(acme, "member", "M. Member", "M. Member", cancellationToken);
        var reader = await MemberAsync(acme, "reader", "R. Reader", "R. Reader", cancellationToken);
        var noGrant = await MemberAsync(acme, "nogrant", "N. Grant", "N. Grant", cancellationToken);

        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, project, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, sibling, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, member, project, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.AutomationService, reader, project, cancellationToken);

        return new ReportEndpointWorld(
            acme, project, sibling, umbraProject, run, siblingRun, lead, member, reader, noGrant);
    }

    private async Task<Guid> ProjectAsync(Guid companyId, string key, string name, CancellationToken cancellationToken)
    {
        var project = await seed.NamedProjectAsync(companyId, key, name, cancellationToken);
        await seed.ProjectDefaultsAsync(companyId, project, cancellationToken);
        return project;
    }

    private async Task<Guid> MemberAsync(
        Guid companyId, string mailbox, string canonicalName, string displayName, CancellationToken cancellationToken)
    {
        var user = await seed.AccountAsync($"{mailbox}-{companyId:N}@re.example.test", canonicalName, null, cancellationToken);
        await seed.MembershipAsync(companyId, user, displayName, MembershipState.Active, cancellationToken);
        return user;
    }
}
