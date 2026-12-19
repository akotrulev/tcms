namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The port of the Java <c>TimeTestBase</c> (plan 032 Q1). The projection is written directly: <c>time</c> reads <c>issue_fact</c> and
/// nothing else of the tracker, and it is fed by an outbox delivery. The Java's <c>wipeTime</c> has no port: each test seeds a company
/// of its own.
/// </summary>
public sealed partial class Seed
{
    /// <summary>One <c>issue_fact</c> row in <paramref name="projectId"/>, for an issue that need not exist.</summary>
    public async Task<Guid> TimeIssueFactAsync(Guid companyId, Guid projectId, TimeIssueRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO issue_fact (issue_id, company_id, project_id, issue_key, title, type_name, type_level,
                                    counts_toward_completion, status_name, status_kind, epic_id, estimate_hours,
                                    created_at, status_entered_at)
            VALUES (@id, @company, @project, @key, @title, @type, @level, true, 'Backlog', 'NOT_STARTED',
                    CAST(@epic AS uuid), CAST(@estimate AS numeric), now(), now())
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("key", row.Key),
            ("title", row.Title),
            ("type", row.TypeLevel == "EPIC" ? "Epic" : "Story"),
            ("level", row.TypeLevel),
            ("epic", (object?)row.EpicId ?? DBNull.Value),
            ("estimate", (object?)row.EstimateHours ?? DBNull.Value));
        return id;
    }
}
