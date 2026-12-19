using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Every company-owned table's rows of one company, hashed: what "wrote nothing" is compared with. The table list comes from
/// <c>information_schema</c>, so a table a later migration adds is covered, and it is read as the superuser, so row-level
/// security cannot make two empty reads agree. Bounded to one company, because the database is shared by fixtures that run
/// beside this one (the Java hashed whole tables on a database it had to itself).
/// </summary>
public sealed class CompanySnapshot(string superuserConnectionString)
{
    public async Task<IReadOnlyDictionary<string, string>> TakeAsync(
        Guid companyId, CancellationToken cancellationToken, params string[] except)
    {
        await using var connection = new NpgsqlConnection(superuserConnectionString);
        await connection.OpenAsync(cancellationToken);
        var tables = await TablesAsync(connection, cancellationToken);
        Assert.That(tables, Has.Count.GreaterThan(50), "information_schema stopped finding the company-owned tables");
        var digests = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables.Except(except))
        {
            await using var digest = new NpgsqlCommand(
                $"SELECT coalesce(md5(string_agg(t::text, '|' ORDER BY t::text)), 'empty') FROM \"{table}\" t WHERE t.company_id = @company",
                connection);
            digest.Parameters.AddWithValue("company", companyId);
            digests[table] = (string)(await digest.ExecuteScalarAsync(cancellationToken))!;
        }

        return digests;
    }

    private static async Task<IReadOnlyList<string>> TablesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var select = new NpgsqlCommand(
            """
            SELECT table_name FROM information_schema.columns
             WHERE table_schema = 'public' AND column_name = 'company_id'
             ORDER BY table_name
            """,
            connection);
        await using var reader = await select.ExecuteReaderAsync(cancellationToken);
        var tables = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }
}
