using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>One ingestion job's outcome as stored.</summary>
public sealed record StoredIngestionJob(string Status, string? Error);

/// <summary>The columns an ingestion writes on a case's execution.</summary>
public sealed record IngestedExecution(string? StatusKind, long? DurationMs, string? Comment, Guid? ExecutedBy, Guid? ExecutedByToken);

/// <summary>The columns of a run an ingestion writes.</summary>
public sealed record IngestedRun(Guid Id, string Source, string Status, string? CommitSha, string? Branch);

/// <summary>
/// Reads what an ingestion left behind as <c>tcms_owner</c> on the target's database, in a transaction set to the company (plan
/// 028 Q5). Every read is company-wide: a test's company is its own.
/// </summary>
public sealed class IngestionProbe(string ownerConnectionString)
{
    public Task<IReadOnlyList<StoredIngestionJob>> JobsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT status, error FROM ingestion_job ORDER BY created_at, id",
            reader => new StoredIngestionJob(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1)),
            cancellationToken);

    public Task<IReadOnlyList<IngestedRun>> RunsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT id, source, status, commit_sha, branch FROM test_run ORDER BY created_at, id",
            reader => new IngestedRun(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4)),
            cancellationToken);

    /// <summary>The case's executions, one per run that holds it.</summary>
    public Task<IReadOnlyList<IngestedExecution>> ExecutionsOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT s.kind, e.duration_ms, e.comment, e.executed_by, e.executed_by_token
              FROM test_execution e LEFT JOIN case_status s ON s.id = e.status_id
             WHERE e.case_id = @case ORDER BY e.id
            """,
            reader => new IngestedExecution(
                reader.IsDBNull(0) ? null : reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetInt64(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetGuid(3),
                reader.IsDBNull(4) ? null : reader.GetGuid(4)),
            cancellationToken,
            ("case", caseId));

    public Task<long> ExecutionCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM test_execution", cancellationToken);

    public Task<long> MappingCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM automation_key_mapping", cancellationToken);

    public Task<long> LiveCaseCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM test_case WHERE deleted_at IS NULL", cancellationToken);

    private async Task<long> CountAsync(Guid companyId, string sql, CancellationToken cancellationToken) =>
        (await QueryAsync(companyId, sql, reader => reader.GetInt64(0), cancellationToken))[0];

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, read, cancellationToken, parameters);
    }
}
