namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the delivery analytics read, written past the API as the Java <c>AnalyticsIsolationTest</c> wrote them (plan 031
/// Q3, D17): a release created weeks ago and issues with histories older than it. Neither the API, which stamps the current
/// time, nor the outbox delivery that fills <c>issue_fact</c> can produce those instants.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A planned release created at <paramref name="createdAt"/>.</summary>
    public async Task<Guid> DatedReleaseAsync(
        Guid companyId, Guid projectId, string version, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO release (id, company_id, project_id, version, sort_key, status, created_at, updated_at)
            VALUES (@id, @company, @project, @version, '00002.00004.00000.4', 'PLANNED', @at, @at)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("version", version),
            ("at", createdAt.ToUniversalTime()));
        return id;
    }

    /// <summary>One <c>issue_fact</c> row for an issue that need not exist.</summary>
    public Task IssueFactAsync(Guid companyId, Guid projectId, DeliveryIssueRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        return InCompanyAsync(
            companyId,
            """
            INSERT INTO issue_fact (issue_id, company_id, project_id, issue_key, title, type_name, type_level,
                                    counts_toward_completion, status_name, status_kind, release_id, release_assigned_at,
                                    created_at, status_entered_at, done_at)
            VALUES (@id, @company, @project, @key, @title, 'Story', 'STORY', true, 'Backlog', @kind,
                    CAST(@release AS uuid), CAST(@assigned AS timestamptz), @created, @created, CAST(@done AS timestamptz))
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("key", row.Key),
            ("title", row.Title),
            ("kind", row.StatusKind),
            ("release", (object?)row.ReleaseId ?? DBNull.Value),
            ("assigned", (object?)row.ReleaseAssignedAt?.ToUniversalTime() ?? DBNull.Value),
            ("created", row.CreatedAt.ToUniversalTime()),
            ("done", (object?)row.DoneAt?.ToUniversalTime() ?? DBNull.Value));
    }
}
