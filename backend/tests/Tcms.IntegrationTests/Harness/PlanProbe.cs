using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A plan's two criteria columns as text; null where the column is SQL NULL ("nobody has decided").</summary>
public sealed record StoredCriteria(string? Entry, string? Exit);

/// <summary>
/// Reads what a plan write left behind as <c>tcms_owner</c> on the target's database, in a transaction set to the company
/// so row-level security is in force (plan 028 Q1): a row of the other company is as absent here as it was to the Java
/// tests' app role.
/// </summary>
public sealed class PlanProbe(string ownerConnectionString)
{
    /// <summary>Every <c>test_plan</c> row of the company, soft-deleted ones included.</summary>
    public Task<long> CountAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT count(*) FROM test_plan", reader => reader.GetInt64(0), cancellationToken);

    public Task<long> ScopeItemCountAsync(Guid companyId, Guid planId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM plan_scope_item WHERE plan_id = @plan",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("plan", planId));

    /// <summary>The suite or case id of every scope line of the plan that names one.</summary>
    public Task<IReadOnlyList<Guid>> ScopeTargetsAsync(Guid companyId, Guid planId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT COALESCE(suite_id, case_id) FROM plan_scope_item WHERE plan_id = @plan AND COALESCE(suite_id, case_id) IS NOT NULL",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("plan", planId));

    /// <summary>The section names of the plan's scope lines that sit under one.</summary>
    public Task<IReadOnlyList<string>> SectionNamesAsync(Guid companyId, Guid planId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT section_name FROM plan_scope_item WHERE plan_id = @plan AND section_name IS NOT NULL ORDER BY section_name",
            reader => reader.GetString(0),
            cancellationToken,
            ("plan", planId));

    /// <summary>
    /// One <c>test_plan</c> column as Postgres prints it, null for SQL NULL; <paramref name="column"/> is a literal of the
    /// test. Fails when the company holds no such plan.
    /// </summary>
    public Task<string?> ColumnAsync(Guid companyId, Guid planId, string column, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            $"SELECT CAST({column} AS text) FROM test_plan WHERE id = @plan",
            reader => reader.IsDBNull(0) ? null : reader.GetString(0),
            cancellationToken,
            ("plan", planId));

    public Task<StoredCriteria> CriteriaAsync(Guid companyId, Guid planId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT CAST(entry_criteria AS text), CAST(exit_criteria AS text) FROM test_plan WHERE id = @plan",
            reader => new StoredCriteria(reader.IsDBNull(0) ? null : reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1)),
            cancellationToken,
            ("plan", planId));

    public Task<IReadOnlyList<int>> VersionNumbersAsync(Guid companyId, Guid planId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT version_no FROM test_plan_version WHERE plan_id = @plan ORDER BY version_no",
            reader => reader.GetInt32(0),
            cancellationToken,
            ("plan", planId));

    public Task<string> SnapshotAsync(Guid companyId, Guid planId, int versionNo, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT CAST(snapshot AS text) FROM test_plan_version WHERE plan_id = @plan AND version_no = @version",
            reader => reader.GetString(0),
            cancellationToken,
            ("plan", planId),
            ("version", versionNo));

    /// <summary>The ids of the company's audit rows now, to read what a later request added with <see cref="AuditSinceAsync"/>.</summary>
    public async Task<IReadOnlySet<Guid>> AuditMarkAsync(Guid companyId, CancellationToken cancellationToken) =>
        (await new CaseWriteProbe(ownerConnectionString).AuditRowsAsync(companyId, cancellationToken)).Select(row => row.Id).ToHashSet();

    /// <summary>The company's audit rows that <paramref name="mark"/> does not hold, oldest first.</summary>
    public async Task<IReadOnlyList<StoredAudit>> AuditSinceAsync(Guid companyId, IReadOnlySet<Guid> mark, CancellationToken cancellationToken) =>
        (await new CaseWriteProbe(ownerConnectionString).AuditRowsAsync(companyId, cancellationToken))
            .Where(row => !mark.Contains(row.Id))
            .Reverse()
            .ToList();

    /// <summary>Roles of the seeded catalogue that hold <c>plan:create</c> without <c>plan:edit</c>.</summary>
    public Task<long> RolesCreatingPlansWithoutEditingAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            """
            SELECT count(*) FROM role_permission rp
             WHERE rp.permission_key = 'plan:create'
               AND NOT EXISTS (SELECT 1 FROM role_permission rp2
                                WHERE rp2.role_id = rp.role_id AND rp2.permission_key = 'plan:edit')
            """,
            reader => reader.GetInt64(0),
            cancellationToken);

    /// <summary>How many roles of the seeded catalogue hold <c>plan:create</c> — the guard that the check above reads rows.</summary>
    public Task<long> RolesCreatingPlansAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM role_permission WHERE permission_key = 'plan:create'",
            reader => reader.GetInt64(0),
            cancellationToken);

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, read, cancellationToken, parameters);
    }

    private async Task<T> SingleAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        var rows = await QueryAsync(companyId, sql, read, cancellationToken, parameters);
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException($"{rows.Count} rows, not one, from: {sql}");
    }
}
