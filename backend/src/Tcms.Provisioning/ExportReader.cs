using System.Runtime.CompilerServices;
using Npgsql;
using NpgsqlTypes;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;

namespace Tcms.Provisioning;

/// <summary>
/// The export's reads, on the one connection whose transaction is its snapshot. Statements carry no timeout: a large
/// company's table may take longer than Npgsql's thirty seconds to start answering.
/// </summary>
internal sealed class ExportReader(NpgsqlConnection connection, Guid companyId)
{
    /// <summary><c>app.current_company</c> as the session holds it; null when it was never set.</summary>
    public async Task<string?> CurrentCompanyAsync(CancellationToken cancellationToken)
    {
        await using var command = Command("SELECT current_setting('app.current_company', true)");
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    public Task<IReadOnlyList<string>> TablesAsync(CancellationToken cancellationToken) =>
        StringsAsync("SELECT tablename::text FROM pg_tables WHERE schemaname = 'public'", cancellationToken);

    /// <summary>The policy is the authority; the column alone is enough for the tables that carry one and no policy.</summary>
    public async Task<IReadOnlySet<string>> CompanyOwnedTablesAsync(CancellationToken cancellationToken) =>
        (await StringsAsync(
            """
            SELECT tablename::text FROM pg_policies WHERE schemaname = 'public' AND policyname = 'company_isolation'
            UNION
            SELECT table_name::text FROM information_schema.columns WHERE table_schema = 'public' AND column_name = 'company_id'
            """,
            cancellationToken)).ToHashSet(StringComparer.Ordinal);

    /// <summary>Each table's primary-key columns, in key order.</summary>
    public async Task<ILookup<string, string>> PrimaryKeysAsync(CancellationToken cancellationToken)
    {
        await using var command = Command(
            """
            SELECT c.relname::text, a.attname::text
              FROM pg_index i
              JOIN pg_class c ON c.oid = i.indrelid
              JOIN pg_namespace n ON n.oid = c.relnamespace
              JOIN unnest(i.indkey) WITH ORDINALITY AS k(attnum, ord) ON true
              JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = k.attnum
             WHERE i.indisprimary AND n.nspname = 'public'
             ORDER BY c.relname, k.ord
            """);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var columns = new List<(string Table, string Column)>();
        while (await reader.ReadAsync(cancellationToken))
        {
            columns.Add((reader.GetString(0), reader.GetString(1)));
        }

        return columns.ToLookup(row => row.Table, row => row.Column, StringComparer.Ordinal);
    }

    /// <summary>The highest migration number in DbUp's journal, as the Java manifest carried Flyway's.</summary>
    public async Task<int> SchemaVersionAsync(CancellationToken cancellationToken) =>
        (await StringsAsync($"SELECT scriptname::text FROM {ExportTables.Quoted(TcmsMigrator.JournalTable)}", cancellationToken))
        .Max(MigrationScriptOrder.VersionOf);

    public async Task<long> CountAsync(string table, CancellationToken cancellationToken)
    {
        await using var command = CompanyCommand($"SELECT count(*) FROM {ExportTables.Quoted(table)} WHERE company_id = @company");
        return (long)(await command.ExecuteScalarAsync(cancellationToken) ?? 0L);
    }

    /// <summary><paramref name="table"/>'s rows, one JSON text each, streamed.</summary>
    public async IAsyncEnumerable<string> RowsAsync(
        string table,
        IEnumerable<string> keyColumns,
        IReadOnlyList<string> dropped,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var command = CompanyCommand(ExportTables.SelectRowsOf(table, [.. keyColumns]));
        command.Parameters.Add(new NpgsqlParameter<string[]>("dropped", [.. dropped]) { NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Text });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            yield return reader.GetString(0);
        }
    }

    /// <summary>
    /// The three blob-bearing columns, read as keys: the rows are the authority, never a listing of the company's directory,
    /// which holds what failed writes left behind. A null key is not a missing blob.
    /// </summary>
    public async Task<IReadOnlyList<ExportBlobRef>> BlobRefsAsync(CancellationToken cancellationToken) =>
    [
        .. await BlobRefsAsync(StorageRoot.Evidence, "attachment", "storage_key", cancellationToken),
        .. await BlobRefsAsync(StorageRoot.Reports, "report_artifact", "storage_key", cancellationToken),
        .. await BlobRefsAsync(StorageRoot.RawReports, "ingestion_job", "raw_storage_key", cancellationToken),
    ];

    private async Task<IReadOnlyList<ExportBlobRef>> BlobRefsAsync(
        StorageRoot root, string table, string column, CancellationToken cancellationToken)
    {
        await using var command = CompanyCommand(
            $"SELECT id::text, {column} FROM {table} WHERE company_id = @company AND {column} IS NOT NULL ORDER BY id");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var refs = new List<ExportBlobRef>();
        while (await reader.ReadAsync(cancellationToken))
        {
            refs.Add(new ExportBlobRef(root, table, reader.GetString(0), reader.GetString(1)));
        }

        return refs;
    }

    private async Task<IReadOnlyList<string>> StringsAsync(string sql, CancellationToken cancellationToken)
    {
        await using var command = Command(sql);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var values = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private NpgsqlCommand CompanyCommand(string sql)
    {
        var command = Command(sql);
        command.Parameters.AddWithValue("company", companyId);
        return command;
    }

    private NpgsqlCommand Command(string sql) => new(sql, connection) { CommandTimeout = 0 };
}
