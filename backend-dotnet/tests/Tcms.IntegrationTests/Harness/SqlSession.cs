using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One database session as one role — the app in a company, the app with none, the owner, the superuser — for
/// the schema tests, whose subject is the schema itself: a trigger, a function, a check, a policy. The test owns
/// the statement's text; every value travels as a bound parameter (<c>@name</c>).
/// </summary>
public sealed class SqlSession(NpgsqlConnection connection) : IAsyncDisposable
{
    public static async Task<SqlSession> AppInCompanyAsync(
        DbConnectionFactory connections, Guid companyId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connections);
        return new SqlSession(await connections.OpenAppInCompanyAsync(companyId, cancellationToken));
    }

    public static async Task<SqlSession> AppAsync(DbConnectionFactory connections, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connections);
        return new SqlSession(await connections.OpenAppAsync(cancellationToken));
    }

    public static async Task<SqlSession> OwnerAsync(DbConnectionFactory connections, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connections);
        return new SqlSession(await connections.OpenOwnerAsync(cancellationToken));
    }

    public static async Task<SqlSession> SuperuserAsync(DbConnectionFactory connections, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connections);
        return new SqlSession(await connections.OpenSuperuserAsync(cancellationToken));
    }

    /// <summary>The superuser on a <see cref="ScratchDatabase"/>.</summary>
    public static async Task<SqlSession> SuperuserAsync(ScratchDatabase database, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(database);
        var connection = new NpgsqlConnection(database.SuperuserConnectionString);
        await connection.OpenAsync(cancellationToken);
        return new SqlSession(connection);
    }

    /// <summary>Runs <paramref name="sql"/>; a refusal arrives as the <see cref="PostgresException"/> the server sent.</summary>
    public async Task ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var command = Command(sql, parameters);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>The first column of every row, as text (null as an empty string).</summary>
    public async Task<IReadOnlyList<string>> StringsAsync(
        string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var command = Command(sql, parameters);
        var values = new List<string>();
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            values.Add(await rows.IsDBNullAsync(0, cancellationToken) ? string.Empty : rows.GetString(0));
        }

        return values;
    }

    /// <summary>The first column of the one row <paramref name="sql"/> must return.</summary>
    public async Task<T> SingleAsync<T>(string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var command = Command(sql, parameters);
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        if (!await rows.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException($"No row from: {sql}");
        }

        return await rows.GetFieldValueAsync<T>(0, cancellationToken);
    }

    /// <summary>The names of the columns <paramref name="sql"/> returns, in order, without reading a row.</summary>
    public async Task<IReadOnlyList<string>> ColumnNamesAsync(string sql, CancellationToken cancellationToken)
    {
        await using var command = Command(sql, []);
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        return Enumerable.Range(0, rows.FieldCount).Select(rows.GetName).ToList();
    }

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    private NpgsqlCommand Command(string sql, (string Name, object Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }
}
