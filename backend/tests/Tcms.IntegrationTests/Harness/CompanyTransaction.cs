using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One transaction as <c>tcms_owner</c> with <c>app.current_company</c> set to one company for its whole life: what the case-health
/// fixture writes its hundred rows through, and what its probe reads through, so the policy's <c>USING</c> clause bounds every statement
/// (plan 027 Q7). A pooled connection, because a fixture of that size opens two per test and a run of them must not run the ephemeral ports out (D16).
/// </summary>
public sealed class CompanyTransaction : IAsyncDisposable
{
    private readonly NpgsqlConnection connection;
    private readonly NpgsqlTransaction transaction;

    private CompanyTransaction(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        this.connection = connection;
        this.transaction = transaction;
    }

    public static async Task<CompanyTransaction> BeginAsync(string ownerConnectionString, Guid companyId, CancellationToken cancellationToken)
    {
        var pooled = new NpgsqlConnectionStringBuilder(ownerConnectionString) { Pooling = true, MaxPoolSize = 20 }.ConnectionString;
        var connection = new NpgsqlConnection(pooled);
        await connection.OpenAsync(cancellationToken);
        var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var scope = new NpgsqlCommand("SELECT set_config('app.current_company', @company, true)", connection, transaction))
        {
            scope.Parameters.AddWithValue("company", companyId.ToString("D"));
            await scope.ExecuteNonQueryAsync(cancellationToken);
        }

        return new CompanyTransaction(connection, transaction);
    }

    public async Task<int> ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(sql, parameters);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Every row of <paramref name="sql"/>, each mapped by <paramref name="read"/> from the reader positioned on it.</summary>
    public async Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(sql, parameters);
        var rows = new List<T>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await transaction.DisposeAsync();
        await connection.DisposeAsync();
    }

    private NpgsqlCommand Command(string sql, (string Name, object? Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
