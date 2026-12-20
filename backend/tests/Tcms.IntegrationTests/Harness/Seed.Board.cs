namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the board, rank and release tests write past the API (plan 030 Q2), as the Java tests did: an issue is put where a test
/// needs it rather than walked there, and the read models another module maintains (<c>case_health</c>, <c>execution_fact</c>) are
/// written directly.
/// </summary>
public sealed partial class Seed
{
    /// <summary>
    /// An issue of the type called <paramref name="typeName"/> in <c>New</c>, under <paramref name="parentKey"/> when given. The rank is
    /// left to the insert trigger.
    /// </summary>
    public Task IssueRowAsync(
        Guid companyId,
        Guid projectId,
        string key,
        long keySeq,
        string typeName,
        string title,
        string? parentKey,
        CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, parent_id, title)
            VALUES (@id, @company, @project, @seq, @key,
                    (SELECT id FROM issue_type WHERE project_id = @project AND name = @type),
                    (SELECT id FROM issue_status WHERE project_id = @project AND name = 'New'),
                    (SELECT id FROM issue WHERE issue_key = CAST(@parent AS text)),
                    @title)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("seq", keySeq),
            ("key", key),
            ("type", typeName),
            ("parent", (object?)parentKey ?? DBNull.Value),
            ("title", title));

    public Task AssignIssueRowAsync(
        Guid companyId, string key, Guid? assigneeId, string priority, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue SET assignee_id = CAST(@assignee AS uuid), priority = @priority WHERE issue_key = @key",
            cancellationToken,
            ("assignee", (object?)assigneeId ?? DBNull.Value),
            ("priority", priority),
            ("key", key));

    /// <summary>A status written onto the issue's row; <c>done_at</c> is stamped for <c>Done</c> and cleared for any other.</summary>
    public Task MoveIssueRowAsync(Guid companyId, Guid projectId, string key, string statusName, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE issue SET status_id = (SELECT id FROM issue_status WHERE project_id = @project AND name = @status),
                             done_at = CASE WHEN @status = 'Done' THEN now() ELSE NULL END
             WHERE issue_key = @key
            """,
            cancellationToken,
            ("project", projectId),
            ("status", statusName),
            ("key", key));

    /// <summary>One acceptance criterion, written as the stored shape.</summary>
    public Task AcceptanceCriterionRowAsync(Guid companyId, string key, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue SET acceptance_criteria = CAST(@criteria AS jsonb) WHERE issue_key = @key",
            cancellationToken,
            ("criteria", """[{"id":"3f1c8a20-0000-4000-8000-000000000001","text":"The guest can pay without an account.","done":false,"position":0}]"""),
            ("key", key));

    /// <summary>One <c>TEST_CASE</c> link, the row <c>PUT /issues/{key}/test-cases</c> writes. The case need not exist.</summary>
    public Task IssueCaseLinkRowAsync(Guid companyId, string key, Guid caseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO issue_link (company_id, issue_id, target_type, target_id)
            VALUES (@company, (SELECT id FROM issue WHERE issue_key = @key), 'TEST_CASE', @case)
            """,
            cancellationToken,
            ("company", companyId),
            ("key", key),
            ("case", caseId));

    public Task TargetIssueRowAsync(Guid companyId, string key, Guid releaseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue SET release_id = @release WHERE issue_key = @key",
            cancellationToken,
            ("release", releaseId),
            ("key", key));

    /// <summary>
    /// One <c>execution_fact</c> row for <paramref name="caseId"/> against release <paramref name="version"/>. The log has no foreign keys,
    /// so the run, its configuration and the case version are made up.
    /// </summary>
    public Task ReleaseResultRowAsync(
        Guid companyId,
        Guid projectId,
        Guid caseId,
        string version,
        string statusKind,
        bool countsAsPass,
        DateTimeOffset executedAt,
        CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO execution_fact (execution_id, company_id, project_id, case_id, case_version_id, run_id, configuration_id,
                                        release_version, status_kind, counts_as_pass, automation_status, source, executed_at)
            VALUES (@id, @company, @project, @case, @caseVersion, @run, @configuration,
                    @release, @kind, @pass, 'MANUAL', 'MANUAL', @at)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("case", caseId),
            ("caseVersion", ids.NewId()),
            ("run", ids.NewId()),
            ("configuration", ids.NewId()),
            ("release", version),
            ("kind", statusKind),
            ("pass", countsAsPass),
            ("at", executedAt.ToUniversalTime()));

    /// <summary>Moves a published release's <c>released_at</c> a day back: the shared host's clock is frozen.</summary>
    public Task BackdateReleasedAtAsync(Guid companyId, Guid releaseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE release SET released_at = released_at - interval '1 day' WHERE id = @release",
            cancellationToken,
            ("release", releaseId));
}
