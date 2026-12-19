namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the artifact tests write past the API (plan 029 Q2), as the Java tests wrote them by SQL: an <c>artifact</c> in a project no
/// caller of the test can reach, a report in the states a pin reads, and a membership named apart from its account. A pinned report needs
/// only these two rows, not the report runner.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A PROJECT-scope external link titled <paramref name="title"/>.</summary>
    public async Task<Guid> ArtifactAsync(Guid companyId, Guid projectId, string title, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO artifact (id, company_id, scope, project_id, category, kind, title, status, external_url)
            VALUES (@id, @company, 'PROJECT', @project, 'Compliance', 'EXTERNAL_URL', @title, 'ACTIVE', 'https://docs.example.test/internal')
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("title", title));
        return id;
    }

    /// <summary>A <c>COMPLETED</c> report job of <paramref name="projectId"/> and the artifact it rendered.</summary>
    public async Task<SeededReport> CompletedReportAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        var report = new SeededReport(ids.NewId(), ids.NewId());
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO report_artifact (id, company_id, format, storage_key, filter_snapshot, generated_at)
            VALUES (@artifact, @company, 'MD', @key, '{}'::jsonb, now());
            INSERT INTO report_job (id, company_id, project_id, type, format, status, artifact_id, requested_at)
            VALUES (@job, @company, @project, 'run_summary', 'MD', 'COMPLETED', @artifact, now())
            """,
            cancellationToken,
            ("artifact", report.ReportArtifactId),
            ("job", report.JobId),
            ("company", companyId),
            ("project", projectId),
            ("key", $"reports/{report.ReportArtifactId:D}.md"));
        return report;
    }

    /// <summary>A <c>RUNNING</c> report job of <paramref name="projectId"/>, which has rendered nothing.</summary>
    public async Task<Guid> RunningReportJobAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO report_job (id, company_id, project_id, type, format, status, requested_at)
            VALUES (@id, @company, @project, 'run_summary', 'MD', 'RUNNING', now())
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId));
        return id;
    }

    /// <summary>What <paramref name="companyId"/> calls this person, leaving the account's own name alone.</summary>
    public Task RenameMembershipAsync(Guid companyId, Guid userId, string displayName, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE company_membership SET display_name = @name WHERE company_id = @company AND user_id = @user",
            cancellationToken,
            ("name", displayName),
            ("company", companyId),
            ("user", userId));
}
