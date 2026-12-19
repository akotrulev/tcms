using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Raw connections as each of the three roles, unpooled, so every connection is a new session: nothing a
/// previous caller set (<c>app.current_company</c> included) is on it unless the test put it there.
/// </summary>
public sealed class DbConnectionFactory(PostgresFixture postgres)
{
    /// <summary>Ground truth, past every policy. Never the subject of a test.</summary>
    public Task<NpgsqlConnection> OpenSuperuserAsync(CancellationToken cancellationToken) =>
        OpenAsync(postgres.SuperuserConnectionString, cancellationToken);

    public Task<NpgsqlConnection> OpenOwnerAsync(CancellationToken cancellationToken) =>
        OpenAsync(postgres.OwnerConnectionString, cancellationToken);

    public Task<NpgsqlConnection> OpenAppAsync(CancellationToken cancellationToken) =>
        OpenAsync(postgres.AppConnectionString, cancellationToken);

    /// <summary>
    /// An app-role session with <paramref name="companyId"/> set for the session — the raw form of what the
    /// interceptor does on each open.
    /// </summary>
    public Task<NpgsqlConnection> OpenAppInCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        OpenInCompanyAsync(postgres.AppConnectionString, companyId, cancellationToken);

    /// <summary>The schema owner with <paramref name="companyId"/> set for the session.</summary>
    public Task<NpgsqlConnection> OpenOwnerInCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        OpenInCompanyAsync(postgres.OwnerConnectionString, companyId, cancellationToken);

    /// <summary>
    /// An app-role session whose previous borrower ran one transaction in <paramref name="companyId"/>,
    /// set transaction-locally as the Java transaction manager did, and committed. Postgres then resets the
    /// setting to <c>''</c> for the rest of the session, not to unset — the second spelling of "no company".
    /// </summary>
    public async Task<NpgsqlConnection> OpenAppRecycledAfterCompanyAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var connection = await OpenAsync(postgres.AppConnectionString, cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var set = new NpgsqlCommand(SetCompanySql(local: true), connection, transaction))
        {
            set.Parameters.AddWithValue("company", companyId.ToString("D"));
            await set.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return connection;
    }

    private static string SetCompanySql(bool local) =>
        local
            ? "SELECT set_config('app.current_company', @company, true)"
            : "SELECT set_config('app.current_company', @company, false)";

    private static async Task<NpgsqlConnection> OpenInCompanyAsync(
        string connectionString, Guid companyId, CancellationToken cancellationToken)
    {
        var connection = await OpenAsync(connectionString, cancellationToken);
        await using var set = new NpgsqlCommand(SetCompanySql(local: false), connection);
        set.Parameters.AddWithValue("company", companyId.ToString("D"));
        await set.ExecuteNonQueryAsync(cancellationToken);
        return connection;
    }

    private static async Task<NpgsqlConnection> OpenAsync(string connectionString, CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
