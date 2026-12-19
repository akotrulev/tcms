namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the suite tests stand on (plan 027 Q1): suites in a named status, the three arms of a suite's membership
/// (cases filed in it, cases added to it, cases a tag rule matches), library conditions and their attachments, and a case's
/// opt-out. The Java fixtures wrote these as SQL through the app role; this writes the same rows as <c>tcms_owner</c> with the
/// company set on each insert.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A suite in <paramref name="projectId"/> described by <paramref name="row"/>.</summary>
    public async Task<Guid> SuiteAsync(Guid companyId, Guid projectId, SuiteRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO suite (id, company_id, project_id, key, key_seq, name, position, lifecycle_status, deleted_at)
            VALUES (@id, @company, @project, @key, @seq, @name, @position, @status,
                    CASE WHEN @deleted THEN TIMESTAMPTZ '2026-01-01T00:00:00Z' END)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("key", row.Key),
            ("seq", row.KeySeq),
            ("name", row.Name),
            ("position", row.Position),
            ("status", row.Status),
            ("deleted", row.Deleted));
        return id;
    }

    /// <summary>
    /// <paramref name="live"/> live cases then <paramref name="deleted"/> soft-deleted ones filed in <paramref name="suiteId"/>,
    /// keyed <c>&lt;prefix&gt;-TC-n</c> — a display key is unique per company, so two suites take two prefixes.
    /// </summary>
    /// <returns>The case ids, in the order written.</returns>
    public async Task<IReadOnlyList<Guid>> SuiteCasesAsync(
        Guid companyId, Guid projectId, Guid suiteId, string prefix, int live, int deleted, CancellationToken cancellationToken)
    {
        var written = new List<Guid>();
        for (var index = 0; index < live + deleted; index++)
        {
            var id = ids.NewId();
            await InCompanyAsync(
                companyId,
                """
                INSERT INTO test_case (id, company_id, project_id, suite_id, key, key_seq, title, deleted_at)
                VALUES (@id, @company, @project, @suite, @key, @seq, @title,
                        CASE WHEN @deleted THEN TIMESTAMPTZ '2026-01-01T00:00:00Z' END)
                """,
                cancellationToken,
                ("id", id),
                ("company", companyId),
                ("project", projectId),
                ("suite", suiteId),
                ("key", $"{prefix}-TC-{index}"),
                ("seq", 900L + index),
                ("title", $"Case {index}"),
                ("deleted", index >= live));
            written.Add(id);
        }

        return written;
    }

    /// <summary><paramref name="tag"/> on <paramref name="caseId"/> — what a suite's tag rule matches.</summary>
    public Task CaseTagAsync(Guid companyId, Guid caseId, string tag, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "INSERT INTO case_tag (company_id, case_id, tag) VALUES (@company, @case, @tag) ON CONFLICT DO NOTHING",
            cancellationToken,
            ("company", companyId),
            ("case", caseId),
            ("tag", tag));

    /// <summary>A rule on <paramref name="suiteId"/> that claims every live case of its project tagged <paramref name="tag"/>.</summary>
    public Task SuiteTagRuleAsync(Guid companyId, Guid suiteId, string tag, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "INSERT INTO suite_tag_rule (company_id, suite_id, tag) VALUES (@company, @suite, @tag) ON CONFLICT DO NOTHING",
            cancellationToken,
            ("company", companyId),
            ("suite", suiteId),
            ("tag", tag));

    /// <summary><paramref name="caseId"/> added to <paramref name="suiteId"/> individually, wherever it is filed.</summary>
    public Task SuiteAddedCaseAsync(Guid companyId, Guid suiteId, Guid caseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "INSERT INTO suite_case (company_id, suite_id, case_id) VALUES (@company, @suite, @case) ON CONFLICT DO NOTHING",
            cancellationToken,
            ("company", companyId),
            ("suite", suiteId),
            ("case", caseId));

    /// <summary>
    /// A library condition of <paramref name="type"/> (<c>PRE</c>, <c>POST</c> or <c>BOTH</c>) in <paramref name="projectId"/>
    /// whose body is the JSON array <paramref name="bodyJson"/>, retired on 2026-01-01 when <paramref name="retired"/>.
    /// </summary>
    public async Task<Guid> LibraryConditionAsync(
        Guid companyId, Guid projectId, string title, string type, string bodyJson, bool retired, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO condition (id, company_id, project_id, title, type, body, deleted_at)
            VALUES (@id, @company, @project, @title, @type, CAST(@body AS jsonb),
                    CASE WHEN @retired THEN TIMESTAMPTZ '2026-01-01T00:00:00Z' END)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("title", title),
            ("type", type),
            ("body", bodyJson),
            ("retired", retired));
        return id;
    }

    /// <summary>
    /// One attachment on <paramref name="suiteId"/> of <paramref name="kind"/> (<c>PRE</c> or <c>POST</c>) at
    /// <paramref name="position"/>: a reference to <paramref name="conditionId"/>, or an inline body when it is null.
    /// </summary>
    public async Task<Guid> SuiteConditionAsync(
        Guid companyId,
        Guid suiteId,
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
            INSERT INTO suite_condition (id, company_id, suite_id, kind, position, condition_id, inline_body)
            VALUES (@id, @company, @suite, @kind, @position, CAST(@condition AS uuid), CAST(@inline AS jsonb))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("suite", suiteId),
            ("kind", kind),
            ("position", position),
            ("condition", (object?)conditionId ?? DBNull.Value),
            ("inline", (object?)inlineBodyJson ?? DBNull.Value));
        return id;
    }

    /// <summary><paramref name="caseId"/> declining the suite attachment <paramref name="suiteConditionId"/>.</summary>
    public Task CaseOptOutAsync(Guid companyId, Guid caseId, Guid suiteConditionId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO case_condition_optout (company_id, case_id, suite_condition_id)
            VALUES (@company, @case, @attachment) ON CONFLICT DO NOTHING
            """,
            cancellationToken,
            ("company", companyId),
            ("case", caseId),
            ("attachment", suiteConditionId));

    /// <summary>Soft-deletes every case filed in <paramref name="suiteId"/>.</summary>
    public Task SoftDeleteCasesInAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_case SET deleted_at = now() WHERE suite_id = @suite",
            cancellationToken,
            ("suite", suiteId));

    /// <summary>
    /// Sets the company's suite key counter to <paramref name="nextValue"/>, as the next allocation will read it: a fixture that
    /// writes <c>TS-1</c>…<c>TS-3</c> by SQL leaves the counter where provisioning put it.
    /// </summary>
    public Task SuiteKeyCounterAsync(Guid companyId, long nextValue, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE key_sequence SET next_value = @next WHERE entity_type = 'SUITE'",
            cancellationToken,
            ("next", nextValue));

    /// <summary>
    /// Turns review on for suites in <paramref name="projectId"/> alone — what the composition tests need for a review row to
    /// exist to be read.
    /// </summary>
    public Task SuiteReviewOnAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO project_settings (project_id, company_id, review_enabled_suite)
            VALUES (@project, @company, true)
            ON CONFLICT (project_id) DO UPDATE SET review_enabled_suite = true
            """,
            cancellationToken,
            ("project", projectId),
            ("company", companyId));
}
