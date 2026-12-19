namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Stages the Java <c>ReportEndpointTest</c> fixture (plan 031 Q3) with fresh ids per test. The two custom roles are the point
/// of it: no built-in role holds <c>report:view</c> without <c>report:export</c>, so no built-in persona can tell the two
/// keys apart. They are instance-level rows, and the fixture that seeds them drops them and runs alone.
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
        var screenOnly = await MemberAsync(acme, "screen", "S. Only", "S. Only", cancellationToken);
        var reportBlind = await MemberAsync(acme, "blind", "R. Blind", "R. Blind", cancellationToken);
        var noGrant = await MemberAsync(acme, "nogrant", "N. Grant", "N. Grant", cancellationToken);

        var screenOnlyRole = await seed.CustomRoleAsync(
            $"Report Reader (031 Q3 {acme:N})", ["project:read", "case:read", "report:view"], cancellationToken);
        var reportBlindRole = await seed.CustomRoleAsync(
            $"Report Blind (031 Q3 {acme:N})", ["project:read", "case:read"], cancellationToken);

        await seed.ProjectGrantAsync(acme, RoleIds.TestLead, lead, project, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestLead, lead, sibling, cancellationToken);
        await seed.ProjectGrantAsync(acme, screenOnlyRole, screenOnly, project, cancellationToken);
        await seed.ProjectGrantAsync(acme, reportBlindRole, reportBlind, project, cancellationToken);

        return new ReportEndpointWorld(
            acme, project, sibling, umbraProject, run, siblingRun, lead, screenOnly, reportBlind, noGrant, screenOnlyRole, reportBlindRole);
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
