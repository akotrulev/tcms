using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads <c>release_version</c> and <c>release_sort_key</c> as the application role in one company (plan 028 Q4), and the catalogue
/// for the tables that carry the key.
/// </summary>
public sealed class ReleaseKeyProbe(DbConnectionFactory connections)
{
    /// <summary>The company's releases in the order the database sorts their keys under the deployment's collation.</summary>
    public async Task<IReadOnlyList<string>> ReleasesInKeyOrderAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAppInCompanyAsync(companyId, cancellationToken);
        await using var command = new NpgsqlCommand("SELECT release_version FROM execution_fact ORDER BY release_sort_key", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var releases = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            releases.Add(reader.GetString(0));
        }

        return releases;
    }

    /// <summary>The company's stored key of each release.</summary>
    public async Task<IReadOnlyDictionary<string, string>> StoredKeysAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAppInCompanyAsync(companyId, cancellationToken);
        await using var command = new NpgsqlCommand("SELECT release_version, release_sort_key FROM execution_fact", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        while (await reader.ReadAsync(cancellationToken))
        {
            keys[reader.GetString(0)] = reader.GetString(1);
        }

        return keys;
    }

    public async Task<IReadOnlyList<string>> TablesWithSortKeyAsync(CancellationToken cancellationToken)
    {
        await using var session = await SqlSession.OwnerAsync(connections, cancellationToken);
        return await session.StringsAsync(
            """
            SELECT table_name::text FROM information_schema.columns
             WHERE table_schema = current_schema() AND column_name = 'release_sort_key'
             ORDER BY table_name
            """,
            cancellationToken);
    }
}
