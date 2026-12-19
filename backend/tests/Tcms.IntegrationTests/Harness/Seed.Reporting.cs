namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the reporting tests write past the API (plan 031 Q1; Q2 and Q3 reuse it): recorded results, the changes made to a
/// case between two refreshes, and the documents a report is computed over.
/// </summary>
public sealed partial class Seed
{
    /// <summary>One execution described by <paramref name="row"/>; the case needs a version row of that number.</summary>
    public async Task<Guid> ResultAsync(Guid companyId, Guid projectId, ResultRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO test_execution
                (id, company_id, project_id, run_id, case_id, case_version_id, status_id, executed_at, duration_ms, executed_by)
            VALUES (@id, @company, @project, @run, @case,
                    (SELECT v.id FROM test_case_version v WHERE v.case_id = @case AND v.version_no = @version),
                    (SELECT s.id FROM case_status s WHERE s.project_id = @project AND s.name = CAST(@status AS text)),
                    CAST(@at AS timestamptz), CAST(@duration AS bigint), CAST(@by AS uuid))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("run", row.RunId),
            ("case", row.CaseId),
            ("version", row.VersionNo),
            ("status", (object?)row.Status ?? DBNull.Value),
            ("at", (object?)row.ExecutedAt?.ToUniversalTime() ?? DBNull.Value),
            ("duration", (object?)row.DurationMs ?? DBNull.Value),
            ("by", (object?)row.ExecutedBy ?? DBNull.Value));
        return id;
    }

    /// <summary>Re-records every execution of the case in the project's status called <paramref name="status"/>.</summary>
    public Task CaseVerdictAmendedAsync(
        Guid companyId, Guid projectId, Guid caseId, string status, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE test_execution
               SET status_id = (SELECT s.id FROM case_status s WHERE s.project_id = @project AND s.name = @status)
             WHERE case_id = @case
            """,
            cancellationToken,
            ("project", projectId),
            ("case", caseId),
            ("status", status));

    /// <summary>Re-records the case's executions that stand in <paramref name="from"/> as <paramref name="to"/>, their times unmoved.</summary>
    public Task CaseVerdictReplacedAsync(
        Guid companyId, Guid projectId, Guid caseId, string from, string to, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE test_execution
               SET status_id = (SELECT s.id FROM case_status s WHERE s.project_id = @project AND s.name = @to)
             WHERE case_id = @case
               AND status_id = (SELECT s.id FROM case_status s WHERE s.project_id = @project AND s.name = @from)
            """,
            cancellationToken,
            ("project", projectId),
            ("case", caseId),
            ("from", from),
            ("to", to));

    /// <summary>When every execution of the case happened, and how long each took.</summary>
    public Task CaseResultTimedAsync(
        Guid companyId, Guid caseId, DateTimeOffset executedAt, long durationMs, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_execution SET executed_at = @at, duration_ms = @duration WHERE case_id = @case",
            cancellationToken,
            ("at", executedAt.ToUniversalTime()),
            ("duration", durationMs),
            ("case", caseId));

    /// <summary>Moves a case's whole history, in the source table and in the fact log alike.</summary>
    public Task CaseHistoryMovedAsync(Guid companyId, Guid caseId, DateTimeOffset to, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE test_execution SET executed_at = @at WHERE case_id = @case;
            UPDATE execution_fact SET executed_at = @at WHERE case_id = @case;
            """,
            cancellationToken,
            ("at", to.ToUniversalTime()),
            ("case", caseId));

    /// <summary>Takes every classification off the case.</summary>
    public Task CaseDeclassifiedAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId, "DELETE FROM case_classification WHERE case_id = @case", cancellationToken, ("case", caseId));

    /// <summary>Refiles the case in <paramref name="suiteId"/>.</summary>
    public Task CaseMovedAsync(Guid companyId, Guid caseId, Guid suiteId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_case SET suite_id = @suite WHERE id = @case",
            cancellationToken,
            ("suite", suiteId),
            ("case", caseId));

    /// <summary>Quarantines a case that already has a <c>case_flake</c> row, leaving its derived columns alone.</summary>
    public Task CaseQuarantinedAsync(
        Guid companyId, Guid caseId, Guid decider, string reason, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE case_flake
               SET quarantined = true, quarantined_at = now(), quarantined_by = @decider, quarantine_reason = @reason
             WHERE case_id = @case
            """,
            cancellationToken,
            ("decider", decider),
            ("reason", reason),
            ("case", caseId));

    /// <summary>Puts the run on <paramref name="configurationId"/> instead of the project's default.</summary>
    public Task RunConfigurationAsync(Guid companyId, Guid runId, Guid configurationId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_run SET configuration_id = @configuration WHERE id = @run",
            cancellationToken,
            ("configuration", configurationId),
            ("run", runId));

    /// <summary>Drops the plan's scope line naming the case.</summary>
    public Task PlanScopeCaseRemovedAsync(Guid companyId, Guid planId, Guid caseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "DELETE FROM plan_scope_item WHERE plan_id = @plan AND case_id = @case",
            cancellationToken,
            ("plan", planId),
            ("case", caseId));

    /// <summary>A page at the root of the project's documentation space, which the project's defaults create.</summary>
    public async Task<Guid> PublishedPageAsync(Guid companyId, Guid projectId, PageRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO doc_page
                (id, company_id, space_id, project_id, key, key_seq, path, slug, title, status, current_version_no)
            SELECT @id, @company, space.id, @project, @key, @seq, CAST(@path AS ltree), @path, @title, 'PUBLISHED', 1
              FROM doc_space space
             WHERE space.project_id = @project
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("key", row.Key),
            ("seq", row.KeySeq),
            ("path", row.Path),
            ("title", row.Title));
        return id;
    }

    /// <summary>Where the run's results came from (<c>MANUAL</c>, <c>INGESTED</c>).</summary>
    public Task RunSourceAsync(Guid companyId, Guid runId, string source, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_run SET source = @source WHERE id = @run",
            cancellationToken,
            ("source", source),
            ("run", runId));

    /// <summary>The page's lifecycle status and current version number.</summary>
    public Task PageStandingAsync(Guid companyId, Guid pageId, string status, int versionNo, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE doc_page SET status = @status, current_version_no = @version WHERE id = @page",
            cancellationToken,
            ("status", status),
            ("version", versionNo),
            ("page", pageId));

    /// <summary>One block of a page, its content the <c>{"text", "level"}</c> shape.</summary>
    public async Task<Guid> DocBlockAsync(Guid companyId, Guid pageId, BlockRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO doc_block (id, company_id, page_id, position, block_type, content)
            VALUES (@id, @company, @page, @position, @type,
                    jsonb_strip_nulls(jsonb_build_object('text', CAST(@text AS text), 'level', CAST(@level AS int))))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("page", pageId),
            ("position", row.Position),
            ("type", row.Type),
            ("text", row.Text),
            ("level", (object?)row.Level ?? DBNull.Value));
        return id;
    }

    /// <summary>Retires a classification value, its links to cases untouched.</summary>
    public Task ClassificationValueRetiredAsync(Guid companyId, Guid valueId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE classification_value SET deleted_at = now() WHERE id = @value",
            cancellationToken,
            ("value", valueId));

    /// <summary>Rewrites who the fact log says executed the case: the log carries no foreign key, so any id is storable.</summary>
    public Task FactExecutorReplacedAsync(Guid companyId, Guid caseId, Guid executedBy, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE execution_fact SET executed_by = @by WHERE case_id = @case",
            cancellationToken,
            ("by", executedBy),
            ("case", caseId));

    /// <summary>
    /// Puts a report job where a worker that died leaves it: <c>RUNNING</c>, claimed at <paramref name="startedAt"/>.
    /// Returns how many rows it wrote, which is none when the company is not the job's.
    /// </summary>
    public async Task<int> ReportJobClaimedAsync(Guid companyId, Guid jobId, DateTimeOffset startedAt, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var written = await rows.ExecuteAsync(
            "UPDATE report_job SET status = 'RUNNING', attempts = 1, started_at = @at WHERE id = @job",
            cancellationToken,
            ("at", startedAt.ToUniversalTime()),
            ("job", jobId));
        await rows.CommitAsync(cancellationToken);
        return written;
    }
}
