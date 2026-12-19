namespace Tcms.IntegrationTests.Harness;

/// <summary>The rows the import tests write past the API (plan 030 Q3).</summary>
public sealed partial class Seed
{
    /// <summary>A <c>RUNNING</c> row exactly as <c>POST /imports</c> commits it, then abandoned.</summary>
    public async Task<Guid> RunningImportAsync(
        Guid companyId, Guid projectId, Guid startedBy, DateTimeOffset startedAt, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO import_run (id, company_id, project_id, provider, site_url, source_project_key, status, started_at, started_by)
            VALUES (@id, @company, @project, 'JIRA_CLOUD', 'https://northwind.atlassian.net', 'PROJ', 'RUNNING', @at, @by)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("at", startedAt.ToUniversalTime()),
            ("by", startedBy));
        return id;
    }

    /// <summary>One label written past the API: the write the "wrote nothing" snapshot has to be able to see.</summary>
    public Task ImportedLabelRowAsync(Guid companyId, Guid projectId, string name, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "INSERT INTO issue_label (id, company_id, project_id, name, color) VALUES (@id, @company, @project, @name, '#123456')",
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("name", name));
}
