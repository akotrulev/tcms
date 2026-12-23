using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>What the database holds about AI work, read as the superuser: ground truth past every policy (plan 039 Q1).</summary>
public sealed class AssistProbe(string superuserConnectionString)
{
    /// <summary>
    /// Removes every job of every company. The gateway's claim reads across companies, so a job another test left behind
    /// would be claimed by this one.
    /// </summary>
    public Task ClearJobsAsync(CancellationToken cancellationToken) => ExecuteAsync("DELETE FROM ai_job", cancellationToken);

    /// <summary>The database's clock, which dates a company as it is inserted.</summary>
    public async Task<DateTime> NowAsync(CancellationToken cancellationToken)
    {
        var rows = await RowsAsync("SELECT clock_timestamp() AS now", cancellationToken);
        return (DateTime)rows[0]["now"]!;
    }

    public async Task<int> ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(superuserConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = Command(connection, sql, parameters);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Each row as column name to value, a SQL <c>NULL</c> as <c>null</c>.</summary>
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> RowsAsync(
        string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(superuserConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = Command(connection, sql, parameters);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var column in Enumerable.Range(0, reader.FieldCount))
            {
                var value = await reader.GetFieldValueAsync<object>(column, cancellationToken);
                row[reader.GetName(column)] = value is DBNull ? null : value;
            }

            rows.Add(row);
        }

        return rows;
    }

    public async Task<long> CountAsync(string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        var rows = await RowsAsync(sql, cancellationToken, parameters);
        return (long)rows[0].Values.First()!;
    }

    /// <summary>The job's row; the test fails when there is none.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> JobAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var rows = await RowsAsync("SELECT * FROM ai_job WHERE id = @id", cancellationToken, ("id", jobId));
        Assert.That(rows, Has.Count.EqualTo(1), $"ai_job {jobId}");
        return rows[0];
    }

    public Task<long> LeasesOfAsync(Guid jobId, CancellationToken cancellationToken) =>
        CountAsync("SELECT count(*) FROM ai_job_lease WHERE job_id = @id", cancellationToken, ("id", jobId));

    public Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> AgentsOfAsync(Guid projectId, CancellationToken cancellationToken) =>
        RowsAsync("SELECT * FROM server_agent WHERE project_id = @project", cancellationToken, ("project", projectId));

    /// <summary>The company's token rows of <paramref name="purpose"/>, each with the number of secrets that open it.</summary>
    public Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> TokensAsync(
        Guid companyId, string purpose, CancellationToken cancellationToken) =>
        RowsAsync(
            """
            SELECT t.*, (SELECT count(*) FROM api_token_lookup l WHERE l.token_id = t.id) AS lookups
              FROM api_token t WHERE t.company_id = @company AND t.purpose = @purpose ORDER BY t.id
            """,
            cancellationToken,
            ("company", companyId),
            ("purpose", purpose));

    /// <summary>Every audit event of the company as one JSON text each, for a sweep.</summary>
    public async Task<IReadOnlyList<string>> AuditTextsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(
            "SELECT row_to_json(a)::text AS text FROM audit_event a WHERE company_id = @company",
            cancellationToken,
            ("company", companyId));
        return rows.Select(row => (string)row["text"]!).ToList();
    }

    private static NpgsqlCommand Command(NpgsqlConnection connection, string sql, (string Name, object Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }
}
