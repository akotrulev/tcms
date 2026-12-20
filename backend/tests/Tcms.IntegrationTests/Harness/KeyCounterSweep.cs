using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Compares <c>project_key_sequence</c> with the projects <c>tcms_seed_project_defaults</c> ran for, across every company,
/// as the superuser: the table carries <c>FORCE ROW LEVEL SECURITY</c> and no role but the superuser reads past it, so
/// a sweep from one connection needs it. A project the function ran for is one with a Default <c>configuration</c>.
/// </summary>
public sealed class KeyCounterSweep(DbConnectionFactory connections)
{
    /// <summary><c>company / project</c> for every seeded project with no counter row.</summary>
    public Task<IReadOnlyList<string>> SeededProjectsWithoutCounterAsync(CancellationToken cancellationToken) =>
        TextsAsync(
            """
            SELECT p.company_id || ' / ' || p.id
              FROM project p
              JOIN configuration c ON c.company_id = p.company_id AND c.project_id = p.id AND c.is_default
              LEFT JOIN project_key_sequence s ON s.company_id = p.company_id AND s.project_id = p.id
             WHERE s.project_id IS NULL
             ORDER BY 1
            """,
            cancellationToken);

    /// <summary><c>company / project</c> for every counter row whose project is gone.</summary>
    public Task<IReadOnlyList<string>> OrphanedCountersAsync(CancellationToken cancellationToken) =>
        TextsAsync(
            """
            SELECT s.company_id || ' / ' || s.project_id
              FROM project_key_sequence s
              LEFT JOIN project p ON p.company_id = s.company_id AND p.id = s.project_id
             WHERE p.id IS NULL
             ORDER BY 1
            """,
            cancellationToken);

    /// <summary>How many projects carry a Default configuration — what makes the sweep compare something.</summary>
    public async Task<long> SeededProjectCountAsync(CancellationToken cancellationToken) =>
        long.Parse(
            (await TextsAsync(
                """
                SELECT count(*)::text
                  FROM project p
                  JOIN configuration c ON c.company_id = p.company_id AND c.project_id = p.id AND c.is_default
                """,
                cancellationToken)).Single(),
            System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>How many counter rows exist at all; zero is what a skipped backfill looks like.</summary>
    public async Task<long> CounterCountAsync(CancellationToken cancellationToken) =>
        long.Parse(
            (await TextsAsync("SELECT count(*)::text FROM project_key_sequence", cancellationToken)).Single(),
            System.Globalization.CultureInfo.InvariantCulture);

    private async Task<IReadOnlyList<string>> TextsAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var values = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            values.Add(await reader.GetFieldValueAsync<string>(0, cancellationToken));
        }

        return values;
    }
}
