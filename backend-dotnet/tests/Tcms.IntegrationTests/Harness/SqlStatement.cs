using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Runs one test-owned statement on a role's session — the act a privilege test expects refused.</summary>
public static class SqlStatement
{
    public static async Task RunAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var statement = new NpgsqlCommand(sql, connection);
        await statement.ExecuteNonQueryAsync(cancellationToken);
    }
}
