using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the CRM's negative tests read past every policy (plan 032 Q1), as the database's superuser: a row written under the wrong
/// company is hidden by RLS, not refused, so a company-scoped count would miss it.
/// </summary>
public sealed class CrmProbe(string superuserConnectionString)
{
    public async Task<IdentityRowCounts> IdentityRowsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT (SELECT count(*) FROM app_user), (SELECT count(*) FROM company_membership),
                   (SELECT count(*) FROM membership_invitation), (SELECT count(*) FROM user_identity),
                   (SELECT count(*) FROM user_social_identity)
            """,
            connection);
        await using var row = await read.ExecuteReaderAsync(cancellationToken);
        await row.ReadAsync(cancellationToken);
        return new IdentityRowCounts(
            await row.GetFieldValueAsync<long>(0, cancellationToken),
            await row.GetFieldValueAsync<long>(1, cancellationToken),
            await row.GetFieldValueAsync<long>(2, cancellationToken),
            await row.GetFieldValueAsync<long>(3, cancellationToken),
            await row.GetFieldValueAsync<long>(4, cancellationToken));
    }

    /// <summary>Every key of the permission catalogue starting with one of <paramref name="prefixes"/>.</summary>
    public async Task<IReadOnlyList<string>> PermissionKeysAsync(CancellationToken cancellationToken, params string[] prefixes)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            "SELECT key FROM permission WHERE split_part(key, ':', 1) = ANY(@prefixes) ORDER BY key", connection);
        read.Parameters.AddWithValue("prefixes", prefixes);
        var keys = new List<string>();
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            keys.Add(rows.GetString(0));
        }

        return keys;
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(superuserConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
