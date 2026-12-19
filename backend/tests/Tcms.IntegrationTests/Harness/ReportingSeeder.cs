namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows every reporting fixture starts from (plan 031 Q1; Q2 and Q3 reuse it). Each call makes a company of its own,
/// so where the Java classes cleared their tables before each test, nothing here ever meets another test's rows.
/// </summary>
public sealed class ReportingSeeder(Seed seed)
{
    public async Task<ReportingProject> ProjectAsync(string key, CancellationToken cancellationToken)
    {
        var company = await seed.CompanyAsync(cancellationToken);
        await seed.CompanyDefaultsAsync(company, cancellationToken);
        return await ProjectOfAsync(company, key, cancellationToken);
    }

    /// <summary>A further project of a company that already has one.</summary>
    public async Task<ReportingProject> ProjectOfAsync(Guid company, string key, CancellationToken cancellationToken)
    {
        var project = await seed.ProjectAsync(company, key, cancellationToken);
        await seed.ProjectDefaultsAsync(company, project, cancellationToken);
        return new ReportingProject(company, project);
    }

    /// <summary>The approved suite <c>TS-n</c>, whose fact-log path is <c>sn</c>.</summary>
    public Task<Guid> SuiteAsync(ReportingProject at, long number, string name, CancellationToken cancellationToken) =>
        seed.SuiteAsync(at.Company, at.Project, new SuiteRow($"TS-{number}", number, name, "APPROVED"), cancellationToken);

    /// <summary>A case with its version 1, without which it cannot be executed.</summary>
    public async Task<Guid> CaseAsync(ReportingProject at, CaseRow row, CancellationToken cancellationToken)
    {
        var id = await seed.CaseAsync(at.Company, at.Project, row, cancellationToken);
        await VersionAsync(at, id, 1, cancellationToken);
        return id;
    }

    /// <summary>A manual case <c>TC-n</c> with its version 1, filed in <paramref name="suiteId"/> or, when null, nowhere.</summary>
    public Task<Guid> CaseAsync(ReportingProject at, long number, Guid? suiteId, CancellationToken cancellationToken) =>
        CaseAsync(at, new CaseRow($"TC-{number}", number, $"Case TC-{number}") { SuiteId = suiteId }, cancellationToken);

    public Task VersionAsync(ReportingProject at, Guid caseId, int versionNo, CancellationToken cancellationToken) =>
        seed.CaseVersionAsync(
            at.Company,
            caseId,
            new VersionRow(versionNo, null, null, false, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            cancellationToken);

    /// <summary>The manual run <c>TR-n</c> on the default configuration, of <paramref name="planId"/> when one is given.</summary>
    public Task<Guid> RunAsync(ReportingProject at, long number, Guid? planId, CancellationToken cancellationToken) =>
        seed.RunAsync(at.Company, at.Project, new RunRow($"TR-{number}", number, planId), cancellationToken);

    public Task<Guid> ResultAsync(ReportingProject at, ResultRow row, CancellationToken cancellationToken) =>
        seed.ResultAsync(at.Company, at.Project, row, cancellationToken);
}
