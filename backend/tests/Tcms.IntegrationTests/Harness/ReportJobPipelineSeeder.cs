namespace Tcms.IntegrationTests.Harness;

/// <summary>Stages the Java <c>ReportJobPipelineTest</c> fixture (plan 031 Q3) with fresh ids per test.</summary>
public sealed class ReportJobPipelineSeeder(Seed seed)
{
    private static readonly DateTimeOffset Base = new(2026, 3, 9, 9, 0, 0, TimeSpan.Zero);

    private readonly ReportingSeeder reporting = new(seed);

    public async Task<ReportJobPipelineWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await ProjectAsync("Acme", "RJAC", "Acme Product", cancellationToken);
        var umbra = await ProjectAsync("Umbra", "RJUM", "Umbra Product", cancellationToken);

        var lead = await MemberAsync(acme, "lead", "Lead Canonical", "Lead Tester", cancellationToken);
        var noGrant = await MemberAsync(acme, "nobody", "Nobody Canonical", "No Grant", cancellationToken);
        var umbraLead = await MemberAsync(umbra, "umbra", "Umbra Canonical", "Umbra Tester", cancellationToken);
        await seed.ProjectGrantAsync(acme.Company, RoleIds.TestLead, lead, acme.Project, cancellationToken);
        await seed.ProjectGrantAsync(umbra.Company, RoleIds.TestLead, umbraLead, umbra.Project, cancellationToken);

        var billing = await reporting.SuiteAsync(acme, 1, "Billing", cancellationToken);
        var passed = await reporting.CaseAsync(acme, 1, billing, cancellationToken);
        var failed = await reporting.CaseAsync(acme, 2, billing, cancellationToken);
        var run = await seed.RunAsync(
            acme.Company, acme.Project, new RunRow("TR-1", 1) { Name = "Release 5.0 regression" }, cancellationToken);
        await reporting.ResultAsync(
            acme, new ResultRow(run, passed, "Passed", Base) { ExecutedBy = lead, DurationMs = 1_000 }, cancellationToken);
        await reporting.ResultAsync(
            acme, new ResultRow(run, failed, "Failed", Base.AddSeconds(60)) { ExecutedBy = lead, DurationMs = 500 }, cancellationToken);

        var umbraBilling = await reporting.SuiteAsync(umbra, 1, "Billing", cancellationToken);
        var umbraCase = await reporting.CaseAsync(umbra, 1, umbraBilling, cancellationToken);
        var umbraRun = await seed.RunAsync(
            umbra.Company, umbra.Project, new RunRow("TR-1", 1) { Name = "Umbra regression" }, cancellationToken);
        await reporting.ResultAsync(
            umbra, new ResultRow(umbraRun, umbraCase, "Passed", Base) { ExecutedBy = umbraLead, DurationMs = 900 }, cancellationToken);

        return new ReportJobPipelineWorld(acme, umbra, run, umbraRun, lead, noGrant, umbraLead);
    }

    private async Task<ReportingProject> ProjectAsync(string company, string key, string name, CancellationToken cancellationToken)
    {
        var companyId = await seed.NamedCompanyAsync(company, cancellationToken);
        await seed.CompanyDefaultsAsync(companyId, cancellationToken);
        var project = await seed.NamedProjectAsync(companyId, key, name, cancellationToken);
        await seed.ProjectDefaultsAsync(companyId, project, cancellationToken);
        return new ReportingProject(companyId, project);
    }

    private async Task<Guid> MemberAsync(
        ReportingProject at, string mailbox, string canonicalName, string displayName, CancellationToken cancellationToken)
    {
        var user = await seed.AccountAsync($"{mailbox}-{at.Company:N}@rj.example.test", canonicalName, null, cancellationToken);
        await seed.MembershipAsync(at.Company, user, displayName, MembershipState.Active, cancellationToken);
        return user;
    }
}
