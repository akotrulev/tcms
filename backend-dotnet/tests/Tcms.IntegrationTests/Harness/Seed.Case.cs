namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the case read tests stand on (plan 027 Q2): cases with every authored column, their steps, classifications,
/// automation tags, condition attachments and flake rows. The Java fixtures wrote these through the app role as SQL; this
/// writes the same rows as <c>tcms_owner</c> with the company set on each insert.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A case in <paramref name="projectId"/> described by <paramref name="row"/>, updated on 2026-01-01.</summary>
    public async Task<Guid> CaseAsync(Guid companyId, Guid projectId, CaseRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO test_case
                (id, company_id, project_id, suite_id, key, key_seq, title, description, objective, expected_outcome,
                 step_format, gherkin_source, priority, severity, estimated_duration_sec, lifecycle_status, automation_status,
                 automation_key, not_automatable_reason, owner_id, created_by, current_version_no, lock_version, updated_at,
                 deleted_at)
            VALUES (@id, @company, @project, CAST(@suite AS uuid), @key, @seq, @title, CAST(@description AS text),
                    CAST(@objective AS text), CAST(@expected AS text), @format, CAST(@gherkin AS text), @priority,
                    CAST(@severity AS text), CAST(@duration AS int), @lifecycle, @automation, CAST(@automationKey AS text),
                    CASE WHEN @automation = 'NOT_AUTOMATABLE' THEN @reason END, CAST(@owner AS uuid), CAST(@createdBy AS uuid),
                    @version, @lock, TIMESTAMPTZ '2026-01-01T00:00:00Z',
                    CASE WHEN @deleted THEN TIMESTAMPTZ '2026-01-01T00:00:00Z' END)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("suite", (object?)row.SuiteId ?? DBNull.Value),
            ("key", row.Key),
            ("seq", row.KeySeq),
            ("title", row.Title),
            ("description", (object?)row.Description ?? DBNull.Value),
            ("objective", (object?)row.Objective ?? DBNull.Value),
            ("expected", (object?)row.ExpectedOutcome ?? DBNull.Value),
            ("format", row.StepFormat),
            ("gherkin", (object?)row.GherkinSource ?? DBNull.Value),
            ("priority", row.Priority),
            ("severity", (object?)row.Severity ?? DBNull.Value),
            ("duration", (object?)row.EstimatedDurationSec ?? DBNull.Value),
            ("lifecycle", row.Lifecycle),
            ("automation", row.Automation),
            ("automationKey", (object?)row.AutomationKey ?? DBNull.Value),
            ("reason", row.NotAutomatableReason),
            ("owner", (object?)row.OwnerId ?? DBNull.Value),
            ("createdBy", (object?)row.CreatedBy ?? DBNull.Value),
            ("version", row.CurrentVersionNo),
            ("lock", row.LockVersion),
            ("deleted", row.Deleted));
        return id;
    }

    /// <summary><paramref name="caseId"/> classified under the value <paramref name="valueId"/>, whichever dimension it belongs to.</summary>
    public Task CaseClassifiedAsync(Guid companyId, Guid caseId, Guid valueId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO case_classification (company_id, case_id, value_id, dimension_id)
            SELECT @company, @case, v.id, v.dimension_id FROM classification_value v WHERE v.id = @value
            ON CONFLICT (case_id, value_id) DO NOTHING
            """,
            cancellationToken,
            ("company", companyId),
            ("case", caseId),
            ("value", valueId));

    /// <summary>
    /// <paramref name="caseId"/> classified under the company-wide value called <paramref name="valueName"/> of the
    /// dimension keyed <paramref name="dimensionKey"/> (<c>test_type</c>, <c>test_level</c>) — a seeded vocabulary whose value
    /// ids are generated and so unknown to the test.
    /// </summary>
    public Task CaseClassifiedByNameAsync(
        Guid companyId, Guid caseId, string dimensionKey, string valueName, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO case_classification (company_id, case_id, value_id, dimension_id)
            SELECT @company, @case, v.id, v.dimension_id
              FROM classification_value v
              JOIN classification_dimension d ON d.id = v.dimension_id
             WHERE d.company_id = @company AND d.project_id IS NULL AND d.key = @dimension AND v.name = @name
            ON CONFLICT (case_id, value_id) DO NOTHING
            """,
            cancellationToken,
            ("company", companyId),
            ("case", caseId),
            ("dimension", dimensionKey),
            ("name", valueName));

    /// <summary>The selection tag <paramref name="tag"/> (<c>@smoke</c>) on <paramref name="caseId"/>.</summary>
    public Task CaseAutomationTagAsync(Guid companyId, Guid caseId, string tag, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO case_automation_tag (company_id, case_id, tag) VALUES (@company, @case, @tag)
            ON CONFLICT (case_id, tag) DO NOTHING
            """,
            cancellationToken,
            ("company", companyId),
            ("case", caseId),
            ("tag", tag));

    /// <summary>One step of <paramref name="caseId"/> described by <paramref name="row"/>.</summary>
    /// <returns>The step's id.</returns>
    public async Task<Guid> CaseStepAsync(Guid companyId, Guid caseId, StepRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO test_step (id, company_id, case_id, position, keyword, action, test_data, expected_result, docstring, datatable)
            VALUES (@id, @company, @case, @position, CAST(@keyword AS text), @action, CAST(@testData AS text),
                    CAST(@expected AS text), CAST(@docstring AS text), CAST(@datatable AS jsonb))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("case", caseId),
            ("position", row.Position),
            ("keyword", (object?)row.Keyword ?? DBNull.Value),
            ("action", row.Action),
            ("testData", (object?)row.TestData ?? DBNull.Value),
            ("expected", (object?)row.ExpectedResult ?? DBNull.Value),
            ("docstring", (object?)row.DocString ?? DBNull.Value),
            ("datatable", (object?)row.DataTableJson ?? DBNull.Value));
        return id;
    }

    /// <summary>
    /// One condition attachment of <paramref name="caseId"/> of <paramref name="kind"/> (<c>PRE</c> or <c>POST</c>) at
    /// <paramref name="position"/>: a reference to <paramref name="conditionId"/>, or an inline body when it is null.
    /// </summary>
    public async Task<Guid> CaseConditionAsync(
        Guid companyId,
        Guid caseId,
        string kind,
        int position,
        Guid? conditionId,
        string? inlineBodyJson,
        CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO case_condition (id, company_id, case_id, kind, position, condition_id, inline_body)
            VALUES (@id, @company, @case, @kind, @position, CAST(@condition AS uuid), CAST(@inline AS jsonb))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("case", caseId),
            ("kind", kind),
            ("position", position),
            ("condition", (object?)conditionId ?? DBNull.Value),
            ("inline", (object?)inlineBodyJson ?? DBNull.Value));
        return id;
    }

    /// <summary>The <c>case_flake</c> row of <paramref name="caseId"/> described by <paramref name="row"/>, computed now over two cells.</summary>
    public Task CaseFlakeAsync(Guid companyId, Guid projectId, Guid caseId, FlakeRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        return InCompanyAsync(
            companyId,
            """
            INSERT INTO case_flake (case_id, company_id, project_id, executions, transitions, alternations, cells, flake_score,
                                    computed_at, quarantined, quarantined_at, quarantined_by, quarantine_reason)
            VALUES (@case, @company, @project, @executions, @transitions, @alternations, 2, CAST(@score AS numeric), now(),
                    @quarantined, CASE WHEN @quarantined THEN now() END, CAST(@decider AS uuid), CAST(@reason AS text))
            """,
            cancellationToken,
            ("case", caseId),
            ("company", companyId),
            ("project", projectId),
            ("executions", row.Executions),
            ("transitions", row.Transitions),
            ("alternations", row.Alternations),
            ("score", (object?)row.Score ?? DBNull.Value),
            ("quarantined", row.Quarantined),
            ("decider", (object?)row.Decider ?? DBNull.Value),
            ("reason", (object?)row.Reason ?? DBNull.Value));
    }
}
