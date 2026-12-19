namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// <c>tracker_binding</c> rows written past the API (plan 029 Q2): the issue-link tests need a binding to resolve and to take away, and
/// the module that writes bindings is not the one under test.
/// </summary>
public sealed partial class Seed
{
    /// <summary>An enabled Jira Cloud binding of <paramref name="projectId"/> to <paramref name="baseUrl"/>.</summary>
    public async Task<Guid> TrackerBindingAsync(Guid companyId, Guid projectId, string baseUrl, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO tracker_binding (id, company_id, project_id, provider, base_url, external_project, config, is_default, enabled)
            VALUES (@id, @company, @project, 'JIRA_CLOUD', @url, 'PAY', '{}'::jsonb, false, true)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("url", baseUrl));
        return id;
    }

    public Task DeleteTrackerBindingAsync(Guid companyId, Guid bindingId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, "DELETE FROM tracker_binding WHERE id = @id", cancellationToken, ("id", bindingId));
}
