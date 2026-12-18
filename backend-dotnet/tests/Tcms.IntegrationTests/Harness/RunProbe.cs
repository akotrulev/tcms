using System.Text.Json.Nodes;
using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>execution.*</c> audit row: what it did, the <c>changes</c> document as stored, its bulk operation and its target.</summary>
public sealed record ExecutionAuditRow(Guid Id, string Action, string Changes, Guid? BulkOperationId, Guid Target);

/// <summary>The three columns a run's lifecycle moves, as stored.</summary>
public sealed record RunLifecycleRow(string Status, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt);

/// <summary>
/// Reads what a run write left behind as <c>tcms_owner</c> on the target's database, in a transaction set to the company so
/// row-level security is in force (plan 028 Q2), so a row of the other company is as absent here as it was to the Java tests'
/// app role.
/// </summary>
public sealed class RunProbe(string ownerConnectionString)
{
    /// <summary>Whether two <c>changes</c> documents are the same JSON, whatever order <c>jsonb</c> gave the keys back in.</summary>
    public static bool SameDocument(string left, string right) => JsonNode.DeepEquals(JsonNode.Parse(left), JsonNode.Parse(right));

    public Task<long> RunCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT count(*) FROM test_run", reader => reader.GetInt64(0), cancellationToken);

    public Task<long> ExecutionCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT count(*) FROM test_execution", reader => reader.GetInt64(0), cancellationToken);

    public Task<long> ExecutionCountOfAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        CountOfRunAsync(companyId, runId, "true", cancellationToken);

    /// <summary>How many of the run's executions hold a verdict or an execution time.</summary>
    public Task<long> RecordedCountAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        CountOfRunAsync(companyId, runId, "(status_id IS NOT NULL OR executed_at IS NOT NULL)", cancellationToken);

    public Task<long> AssignedCountAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        CountOfRunAsync(companyId, runId, "assignee_id IS NOT NULL", cancellationToken);

    /// <summary>The case ids of the run's executions, ordered by case id, one per execution.</summary>
    public Task<IReadOnlyList<Guid>> CaseIdsOfAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT case_id FROM test_execution WHERE run_id = @run ORDER BY case_id",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("run", runId));

    /// <summary>The live cases filed in the suite — filed, not claimed by a tag rule.</summary>
    public Task<IReadOnlyList<Guid>> FiledInAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT id FROM test_case WHERE suite_id = @suite AND deleted_at IS NULL",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("suite", suiteId));

    /// <summary>
    /// One <c>test_run</c> column as Postgres prints it, null for SQL NULL; <paramref name="column"/> is a literal of the test.
    /// Fails when the company holds no such run.
    /// </summary>
    public Task<string?> ColumnAsync(Guid companyId, Guid runId, string column, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            $"SELECT CAST({column} AS text) FROM test_run WHERE id = @run",
            reader => reader.IsDBNull(0) ? null : reader.GetString(0),
            cancellationToken,
            ("run", runId));

    /// <summary>Each execution's <c>release_version|release_sort_key</c>, null where either column is.</summary>
    public Task<IReadOnlyList<string?>> ExecutionReleasesAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        QueryAsync<string?>(
            companyId,
            "SELECT release_version || '|' || release_sort_key FROM test_execution WHERE run_id = @run",
            reader => reader.IsDBNull(0) ? null : reader.GetString(0),
            cancellationToken,
            ("run", runId));

    /// <summary>Each execution of the run with its assignee, null where nobody holds it.</summary>
    public async Task<IReadOnlyDictionary<Guid, Guid?>> AssigneesAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            "SELECT id, assignee_id FROM test_execution WHERE run_id = @run",
            reader => (Id: reader.GetGuid(0), Assignee: reader.IsDBNull(1) ? (Guid?)null : reader.GetGuid(1)),
            cancellationToken,
            ("run", runId)))
        .ToDictionary(row => row.Id, row => row.Assignee);

    public Task<Guid> DefaultConfigurationAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM configuration WHERE project_id = @project AND is_default",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId));

    /// <summary>The company's <c>execution.*</c> audit rows, oldest first.</summary>
    public Task<IReadOnlyList<ExecutionAuditRow>> ExecutionAuditAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT id, action, changes::text, bulk_operation_id, target_ids[1]
              FROM audit_event WHERE action LIKE 'execution.%' ORDER BY occurred_at, id
            """,
            reader => new ExecutionAuditRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? "{}" : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetGuid(3),
                reader.GetGuid(4)),
            cancellationToken);

    /// <summary>The <c>execution.*</c> rows <paramref name="mark"/> does not hold: what was written since it was read.</summary>
    public async Task<IReadOnlyList<ExecutionAuditRow>> ExecutionAuditSinceAsync(
        Guid companyId, IReadOnlyList<ExecutionAuditRow> mark, CancellationToken cancellationToken)
    {
        var seen = mark.Select(row => row.Id).ToHashSet();
        return (await ExecutionAuditAsync(companyId, cancellationToken)).Where(row => !seen.Contains(row.Id)).ToList();
    }

    public Task<RunLifecycleRow> LifecycleAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT status, started_at, completed_at FROM test_run WHERE id = @run",
            reader => new RunLifecycleRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1),
                reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2)),
            cancellationToken,
            ("run", runId));

    /// <summary>The stored verdict's status kind, null when the execution holds none.</summary>
    public Task<string?> VerdictKindAsync(Guid companyId, Guid executionId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT s.kind FROM test_execution e LEFT JOIN case_status s ON s.id = e.status_id WHERE e.id = @execution",
            reader => reader.IsDBNull(0) ? null : reader.GetString(0),
            cancellationToken,
            ("execution", executionId));

    public Task<long> StepResultCountAsync(Guid companyId, Guid executionId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM step_result WHERE execution_id = @execution",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("execution", executionId));

    /// <summary>The project's result status of <paramref name="kind"/>, as its defaults seeded it.</summary>
    public Task<Guid> StatusIdAsync(Guid companyId, Guid projectId, string kind, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM case_status WHERE project_id = @project AND kind = @kind",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId),
            ("kind", kind));

    public Task<Guid> ExecutionIdAsync(Guid companyId, Guid runId, Guid caseId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM test_execution WHERE run_id = @run AND case_id = @case",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("run", runId),
            ("case", caseId));

    /// <summary>The company's outbox rows, oldest first.</summary>
    public Task<IReadOnlyList<OutboxRow>> OutboxAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT id, aggregate_type, aggregate_id, event_type, payload::text, status, attempts, next_attempt_at, last_error
              FROM outbox ORDER BY created_at, id
            """,
            reader => new OutboxRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetInt32(6),
                reader.IsDBNull(7) ? null : reader.GetFieldValue<DateTimeOffset>(7),
                reader.IsDBNull(8) ? null : reader.GetString(8)),
            cancellationToken);

    private Task<long> CountOfRunAsync(Guid companyId, Guid runId, string predicate, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            $"SELECT count(*) FROM test_execution WHERE run_id = @run AND {predicate}",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("run", runId));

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
