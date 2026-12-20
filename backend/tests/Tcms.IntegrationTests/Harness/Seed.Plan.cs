namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>test_plan</c> row written past the API: its display key, the number behind it and its name.</summary>
public sealed record PlanRow(string Key, long KeySeq, string Name);

/// <summary>A <c>plan_scope_item</c> row: at most one of the three targets, and the section it sits under.</summary>
public sealed record PlanScopeRow(Guid? SuiteId = null, Guid? CaseId = null, string? Tag = null, string? Section = null);

/// <summary>A <c>test_run</c> row: its key and number, the plan it executes (none for an ad hoc run) and whether it is soft-deleted.</summary>
public sealed record RunRow(string Key, long KeySeq, Guid? PlanId = null, bool Deleted = false)
{
    /// <summary>The run's name; <c>Run of {Key}</c> when a test does not care.</summary>
    public string? Name { get; init; }
}

/// <summary>
/// Plans, their scope lines, runs and executions written as <c>tcms_owner</c> with the company set on each insert (plan 028
/// Q1; Q2 to Q5 reuse them) — for the facts a test needs a row to exist for, without depending on the endpoint that writes it.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A DRAFT plan in <paramref name="projectId"/> with no scope and no version row.</summary>
    public async Task<Guid> PlanAsync(Guid companyId, Guid projectId, PlanRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            "INSERT INTO test_plan (id, company_id, project_id, key, key_seq, name) VALUES (@id, @company, @project, @key, @seq, @name)",
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("key", row.Key),
            ("seq", row.KeySeq),
            ("name", row.Name));
        return id;
    }

    /// <summary>One scope line of <paramref name="planId"/>; a row the schema refuses arrives as the server's <c>PostgresException</c>.</summary>
    public async Task<Guid> PlanScopeItemAsync(Guid companyId, Guid planId, PlanScopeRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO plan_scope_item (id, company_id, plan_id, suite_id, case_id, tag, section_name, ordinal)
            VALUES (@id, @company, @plan, CAST(@suite AS uuid), CAST(@case AS uuid), CAST(@tag AS text), CAST(@section AS text), 0)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("plan", planId),
            ("suite", (object?)row.SuiteId ?? DBNull.Value),
            ("case", (object?)row.CaseId ?? DBNull.Value),
            ("tag", (object?)row.Tag ?? DBNull.Value),
            ("section", (object?)row.Section ?? DBNull.Value));
        return id;
    }

    /// <summary>Forces the plan's status column, with no review record and no audit row behind it.</summary>
    public Task PlanStatusAsync(Guid companyId, Guid planId, string status, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_plan SET status = @status WHERE id = @plan",
            cancellationToken,
            ("status", status),
            ("plan", planId));

    /// <summary>A NOT_STARTED manual run of <paramref name="projectId"/> on its default configuration, which the project's defaults seed.</summary>
    public async Task<Guid> RunAsync(Guid companyId, Guid projectId, RunRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO test_run (id, company_id, project_id, plan_id, configuration_id, key, key_seq, name, status, source, deleted_at)
            VALUES (@id, @company, @project, CAST(@plan AS uuid),
                    (SELECT id FROM configuration WHERE project_id = @project ORDER BY is_default DESC LIMIT 1),
                    @key, @seq, @name, 'NOT_STARTED', 'MANUAL', CASE WHEN @deleted THEN now() END)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("plan", (object?)row.PlanId ?? DBNull.Value),
            ("key", row.Key),
            ("seq", row.KeySeq),
            ("name", row.Name ?? $"Run of {row.Key}"),
            ("deleted", row.Deleted));
        return id;
    }

    /// <summary>
    /// A not-yet-executed execution of <paramref name="caseId"/> in <paramref name="runId"/>, pinned to the case's newest
    /// version; the case needs a version row (a case created through the API has one, a seeded one takes
    /// <c>CaseVersionAsync</c> first).
    /// </summary>
    public async Task<Guid> ExecutionAsync(Guid companyId, Guid projectId, Guid runId, Guid caseId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO test_execution (id, company_id, project_id, run_id, case_id, case_version_id)
            VALUES (@id, @company, @project, @run, @case,
                    (SELECT v.id FROM test_case_version v WHERE v.case_id = @case ORDER BY v.version_no DESC LIMIT 1))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("run", runId),
            ("case", caseId));
        return id;
    }

    /// <summary>Soft-deletes one case.</summary>
    public Task SoftDeleteCaseAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_case SET deleted_at = now() WHERE id = @case",
            cancellationToken,
            ("case", caseId));
}
