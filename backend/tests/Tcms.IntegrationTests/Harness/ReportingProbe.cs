using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the rows the reporting refreshes write, and the fixture facts their tests rest on, as <c>tcms_owner</c> with the
/// company set (plan 031 Q1), so another company's row is as absent here as it was to the Java tests' app role.
/// </summary>
public sealed class ReportingProbe(string ownerConnectionString)
{
    public Task<IReadOnlyList<Guid>> FactCaseIdsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(companyId, "SELECT case_id FROM execution_fact ORDER BY case_id", reader => reader.GetGuid(0), cancellationToken);

    /// <summary>The case's one fact; fails when it has none or several.</summary>
    public async Task<FactRow> FactAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT project_id, run_id, plan_id, suite_id, suite_path::text, configuration_id, status_kind, counts_as_pass,
                   automation_status, source, duration_ms, executed_at, test_type_id, test_level_id, feature_ids
              FROM execution_fact WHERE case_id = @case
            """,
            reader => new FactRow(
                reader.GetGuid(0),
                reader.GetGuid(1),
                Value<Guid>(reader, 2),
                Value<Guid>(reader, 3),
                Text(reader, 4),
                Value<Guid>(reader, 5),
                reader.GetString(6),
                reader.GetBoolean(7),
                reader.GetString(8),
                reader.GetString(9),
                Value<long>(reader, 10),
                Value<DateTimeOffset>(reader, 11),
                Value<Guid>(reader, 12),
                Value<Guid>(reader, 13),
                reader.GetFieldValue<Guid[]>(14)),
            cancellationToken,
            ("case", caseId))).Single();

    /// <summary>The value called <paramref name="name"/> of the dimension keyed <paramref name="dimensionKey"/>.</summary>
    public async Task<Guid> ClassificationValueIdAsync(
        Guid companyId, string dimensionKey, string name, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT v.id FROM classification_value v
              JOIN classification_dimension d ON d.id = v.dimension_id
             WHERE d.key = @dimension AND v.name = @name
            """,
            reader => reader.GetGuid(0),
            cancellationToken,
            ("dimension", dimensionKey),
            ("name", name))).Single();

    public async Task<FlakeStateRow?> FlakeAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT executions, transitions, alternations, cells, flake_score, last_alternation_at, computed_at, quarantined,
                   quarantine_reason
              FROM case_flake WHERE case_id = @case
            """,
            reader => new FlakeStateRow(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                Value<decimal>(reader, 4),
                Value<DateTimeOffset>(reader, 5),
                Value<DateTimeOffset>(reader, 6),
                reader.GetBoolean(7),
                Text(reader, 8)),
            cancellationToken,
            ("case", caseId))).SingleOrDefault();

    public async Task<SuiteSummaryRow> SuiteSummaryAsync(
        Guid companyId, Guid runId, Guid suiteId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT suite_version_no, passed, failed, blocked, skipped, not_run, total, updated_at
              FROM suite_run_summary WHERE run_id = @run AND suite_id = @suite
            """,
            reader => new SuiteSummaryRow(
                Value<int>(reader, 0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetFieldValue<DateTimeOffset>(7)),
            cancellationToken,
            ("run", runId),
            ("suite", suiteId))).Single();

    /// <summary>The case ids frozen in the summary's <c>membership_snapshot</c>.</summary>
    public Task<IReadOnlyList<Guid>> MembershipSnapshotAsync(
        Guid companyId, Guid runId, Guid suiteId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT CAST(jsonb_array_elements_text(membership_snapshot) AS uuid)
              FROM suite_run_summary WHERE run_id = @run AND suite_id = @suite
            """,
            reader => reader.GetGuid(0),
            cancellationToken,
            ("run", runId),
            ("suite", suiteId));

    public async Task<PlanSnapshotRow?> PlanSnapshotAsync(
        Guid companyId, Guid planId, Guid caseId, Guid configurationId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT execution_id, status_kind, counts_as_pass, executed_at, release_version
              FROM plan_snapshot WHERE plan_id = @plan AND case_id = @case AND configuration_id = @configuration
            """,
            reader => new PlanSnapshotRow(
                Value<Guid>(reader, 0),
                Text(reader, 1),
                Value<bool>(reader, 2),
                Value<DateTimeOffset>(reader, 3),
                Text(reader, 4)),
            cancellationToken,
            ("plan", planId),
            ("case", caseId),
            ("configuration", configurationId))).SingleOrDefault();

    public Task<long> PlanSnapshotCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM plan_snapshot", cancellationToken);

    public Task<long> SuiteSummaryCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM suite_run_summary", cancellationToken);

    /// <summary>The case's executions that hold a verdict.</summary>
    public Task<long> VerdictCountAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        CountAsync(
            companyId,
            "SELECT count(*) FROM test_execution WHERE case_id = @id AND status_id IS NOT NULL",
            cancellationToken,
            ("id", caseId));

    /// <summary>The cases filed in the suite, which a suite defined by a tag rule alone has none of.</summary>
    public Task<long> FiledCountAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM test_case WHERE suite_id = @id", cancellationToken, ("id", suiteId));

    public Task<long> TagRuleCountAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM suite_tag_rule WHERE suite_id = @id", cancellationToken, ("id", suiteId));

    public Task<long> PlanScopeCountAsync(Guid companyId, Guid planId, Guid caseId, CancellationToken cancellationToken) =>
        CountAsync(
            companyId,
            "SELECT count(*) FROM plan_scope_item WHERE plan_id = @plan AND case_id = @case",
            cancellationToken,
            ("plan", planId),
            ("case", caseId));

    /// <summary>The projects of the cases one company session can see among <paramref name="first"/> and <paramref name="second"/>.</summary>
    public Task<IReadOnlyList<Guid>> CaseProjectIdsAsync(
        Guid companyId, Guid first, Guid second, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT project_id FROM test_case WHERE id IN (@first, @second)",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("first", first),
            ("second", second));

    public async Task<Guid> VersionIdAsync(Guid companyId, Guid caseId, int versionNo, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            "SELECT id FROM test_case_version WHERE case_id = @case AND version_no = @no",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("case", caseId),
            ("no", versionNo))).Single();

    private static T? Value<T>(NpgsqlDataReader reader, int column)
        where T : struct =>
        reader.IsDBNull(column) ? null : reader.GetFieldValue<T>(column);

    private static string? Text(NpgsqlDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);

    private async Task<long> CountAsync(
        Guid companyId, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters) =>
        (await QueryAsync(companyId, sql, reader => reader.GetInt64(0), cancellationToken, parameters))[0];

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId,
        string sql,
        Func<NpgsqlDataReader, T> read,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameters)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await rows.QueryAsync(sql, read, cancellationToken, parameters);
    }
}
