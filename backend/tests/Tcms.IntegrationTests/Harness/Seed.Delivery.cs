namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the delivery analytics read, written past the API as the Java <c>AnalyticsIsolationTest</c> wrote them (plan 031
/// Q3, D17): a release created weeks ago and issues with histories older than it. Neither the API, which stamps the current
/// time, nor the outbox delivery that fills <c>issue_fact</c> can produce those instants.
/// </summary>
public sealed partial class Seed
{
    /// <summary>An open release, in a stack of its own, created at <paramref name="createdAt"/>.</summary>
    public async Task<Guid> DatedReleaseAsync(
        Guid companyId, Guid projectId, string version, DateTimeOffset createdAt, CancellationToken cancellationToken) =>
        await StackedReleaseAsync(companyId, projectId, version, null, createdAt, cancellationToken);

    /// <summary>
    /// An open release of <paramref name="version"/>, written past the API in a stack of its own named for it: no operation makes a
    /// release without its stack's first one (plan 036), and a project already holds "Main" with <c>1.0.0</c>.
    /// </summary>
    public async Task<Guid> StackedReleaseAsync(
        Guid companyId,
        Guid projectId,
        string version,
        DateOnly? targetDate,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        var stackId = ids.NewId();
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO stack (id, company_id, project_id, name, "position", created_at, updated_at)
            VALUES (@stack, @company, @project, @name, 1, @at, @at);
            INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status, target_date, created_at, updated_at)
            VALUES (@id, @company, @project, @stack, @version, @sortKey, 'OPEN', CAST(@target AS date), @at, @at)
            """,
            cancellationToken,
            ("id", id),
            ("stack", stackId),
            ("company", companyId),
            ("project", projectId),
            ("name", $"Stack of {version}"),
            ("version", version),
            ("sortKey", Tcms.Http.ReleaseSortKey.Of(version) ?? version),
            ("target", (object?)targetDate ?? DBNull.Value),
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
                                    release_included_at, created_at, status_entered_at, done_at)
            VALUES (@id, @company, @project, @key, @title, 'Story', 'STORY', true, 'Backlog', @kind,
                    CAST(@release AS uuid), CAST(@assigned AS timestamptz), CAST(@included AS timestamptz), @created, @created, CAST(@done AS timestamptz))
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
            ("included", (object?)row.ReleaseIncludedAt?.ToUniversalTime() ?? DBNull.Value),
            ("created", row.CreatedAt.ToUniversalTime()),
            ("done", (object?)row.DoneAt?.ToUniversalTime() ?? DBNull.Value));
    }
}
