using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the migrated schema's catalogue — <c>pg_catalog</c> and <c>information_schema</c> — as the superuser,
/// so no policy and no grant shapes what a schema test sees (plan 025 Q2). It reads the catalogue only, never
/// a row another test wrote, which is what makes the schema fixtures safe to run in parallel.
/// </summary>
public sealed class CatalogProbe(DbConnectionFactory connections)
{
    /// <summary>Every ordinary table in <c>public</c>, sorted.</summary>
    public Task<IReadOnlyList<string>> TablesAsync(CancellationToken cancellationToken) =>
        StringsAsync("SELECT tablename FROM pg_tables WHERE schemaname = 'public' ORDER BY tablename", cancellationToken);

    /// <summary>Each table that has a <c>company_id</c> column, and whether that column is NOT NULL and a uuid.</summary>
    public async Task<IReadOnlyDictionary<string, CompanyIdColumn>> CompanyIdColumnsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT table_name, is_nullable = 'NO', udt_name
              FROM information_schema.columns
             WHERE table_schema = 'public' AND column_name = 'company_id'
            """,
            connection);
        var columns = new Dictionary<string, CompanyIdColumn>(StringComparer.Ordinal);
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            columns[rows.GetString(0)] = new CompanyIdColumn(rows.GetBoolean(1), rows.GetString(2));
        }

        return columns;
    }

    /// <summary>
    /// Every index on an ordinary table in <c>public</c> with its key columns in order — unique constraints
    /// and primary keys included, since each is backed by one. An expression-only index has no columns.
    /// </summary>
    public async Task<IReadOnlyList<TableIndex>> IndexesAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT t.relname, i.relname,
                   coalesce((SELECT array_agg(a.attname::text ORDER BY k.ord)
                               FROM unnest(ix.indkey) WITH ORDINALITY AS k(attnum, ord)
                               JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = k.attnum), '{}')
              FROM pg_index ix
              JOIN pg_class i ON i.oid = ix.indexrelid
              JOIN pg_class t ON t.oid = ix.indrelid
              JOIN pg_namespace n ON n.oid = t.relnamespace
             WHERE n.nspname = 'public' AND t.relkind = 'r'
             ORDER BY t.relname, i.relname
            """,
            connection);
        var indexes = new List<TableIndex>();
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            indexes.Add(new TableIndex(rows.GetString(0), rows.GetString(1), await rows.GetFieldValueAsync<string[]>(2, cancellationToken)));
        }

        return indexes;
    }

    /// <summary>Every ordinary table in <c>public</c> with its row-level security flags.</summary>
    public async Task<IReadOnlyList<TableRowSecurity>> RowSecurityAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT c.relname, c.relrowsecurity, c.relforcerowsecurity
              FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
             WHERE n.nspname = 'public' AND c.relkind = 'r'
             ORDER BY c.relname
            """,
            connection);
        var tables = new List<TableRowSecurity>();
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            tables.Add(new TableRowSecurity(rows.GetString(0), rows.GetBoolean(1), rows.GetBoolean(2)));
        }

        return tables;
    }

    /// <summary>Every row-level security policy in <c>public</c>, as <c>pg_policies</c> prints it.</summary>
    public async Task<IReadOnlyList<RowPolicy>> PoliciesAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            "SELECT tablename, policyname, qual, with_check FROM pg_policies WHERE schemaname = 'public' ORDER BY tablename",
            connection);
        var policies = new List<RowPolicy>();
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            policies.Add(new RowPolicy(
                rows.GetString(0),
                rows.GetString(1),
                await rows.IsDBNullAsync(2, cancellationToken) ? null : rows.GetString(2),
                await rows.IsDBNullAsync(3, cancellationToken) ? null : rows.GetString(3)));
        }

        return policies;
    }

    /// <summary>Every comment on a table, column, constraint or function in <c>public</c>, keyed by what it is on.</summary>
    public async Task<IReadOnlyDictionary<string, string>> CommentsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT CASE WHEN d.objsubid > 0 THEN 'column ' || c.relname || '.' || a.attname
                        ELSE 'table ' || c.relname END,
                   d.description
              FROM pg_description d
              JOIN pg_class c ON c.oid = d.objoid
              JOIN pg_namespace n ON n.oid = c.relnamespace
              LEFT JOIN pg_attribute a ON a.attrelid = d.objoid AND a.attnum = d.objsubid
             WHERE d.classoid = 'pg_class'::regclass AND n.nspname = 'public'
            UNION ALL
            SELECT 'constraint ' || con.conname, d.description
              FROM pg_description d
              JOIN pg_constraint con ON con.oid = d.objoid
              JOIN pg_namespace n ON n.oid = con.connamespace
             WHERE d.classoid = 'pg_constraint'::regclass AND n.nspname = 'public'
            UNION ALL
            SELECT 'function ' || p.proname, d.description
              FROM pg_description d
              JOIN pg_proc p ON p.oid = d.objoid
              JOIN pg_namespace n ON n.oid = p.pronamespace
             WHERE d.classoid = 'pg_proc'::regclass AND n.nspname = 'public'
            """,
            connection);
        var comments = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            comments[rows.GetString(0)] = rows.GetString(1);
        }

        return comments;
    }

    /// <summary>The live columns of every table, view and materialized view in <c>public</c>.</summary>
    public async Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> ColumnsByTableAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT c.relname, a.attname
              FROM pg_attribute a
              JOIN pg_class c ON c.oid = a.attrelid
              JOIN pg_namespace n ON n.oid = c.relnamespace
             WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p', 'v', 'm') AND a.attnum > 0 AND NOT a.attisdropped
            """,
            connection);
        var columns = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            var table = rows.GetString(0);
            if (!columns.TryGetValue(table, out var names))
            {
                names = new HashSet<string>(StringComparer.Ordinal);
                columns[table] = names;
            }

            names.Add(rows.GetString(1));
        }

        return columns.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<string>)pair.Value, StringComparer.Ordinal);
    }

    /// <summary>Every name this database declares: relations, columns, constraints, triggers, types and functions.</summary>
    public async Task<IReadOnlySet<string>> IdentifiersAsync(CancellationToken cancellationToken)
    {
        var names = await StringsAsync(
            """
            SELECT c.relname::text FROM pg_class c
              JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'public'
            UNION
            SELECT a.attname::text FROM pg_attribute a
              JOIN pg_class c ON c.oid = a.attrelid
              JOIN pg_namespace n ON n.oid = c.relnamespace
             WHERE n.nspname = 'public' AND a.attnum > 0 AND NOT a.attisdropped
            UNION
            SELECT con.conname::text FROM pg_constraint con
              JOIN pg_namespace n ON n.oid = con.connamespace WHERE n.nspname = 'public'
            UNION
            SELECT t.tgname::text FROM pg_trigger t WHERE NOT t.tgisinternal
            UNION
            SELECT ty.typname::text FROM pg_type ty
              JOIN pg_namespace n ON n.oid = ty.typnamespace WHERE n.nspname = 'public'
            UNION
            SELECT p.proname::text FROM pg_proc p
            """,
            cancellationToken);
        return names.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Every column of every ordinary table in <c>public</c>: its type as <c>format_type</c> spells it, and its nullability.</summary>
    public async Task<IReadOnlyList<TableColumn>> TableColumnsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT c.relname, a.attname, format_type(a.atttypid, a.atttypmod), NOT a.attnotnull
              FROM pg_attribute a
              JOIN pg_class c ON c.oid = a.attrelid
              JOIN pg_namespace n ON n.oid = c.relnamespace
             WHERE n.nspname = 'public' AND c.relkind = 'r' AND a.attnum > 0 AND NOT a.attisdropped
            """,
            connection);
        var columns = new List<TableColumn>();
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            columns.Add(new TableColumn(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetBoolean(3)));
        }

        return columns;
    }

    /// <summary><c>information_schema.columns.is_generated</c> for one column: <c>ALWAYS</c> or <c>NEVER</c>.</summary>
    public async Task<string> IsGeneratedAsync(string table, string column, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT is_generated FROM information_schema.columns
             WHERE table_schema = 'public' AND table_name = @table AND column_name = @column
            """,
            connection);
        read.Parameters.AddWithValue("table", table);
        read.Parameters.AddWithValue("column", column);
        return (string?)await read.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException($"No column {table}.{column}.");
    }

    /// <summary>The names of the indexes on <paramref name="table"/>.</summary>
    public async Task<IReadOnlyList<string>> IndexNamesAsync(string table, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            "SELECT indexname::text FROM pg_indexes WHERE schemaname = 'public' AND tablename = @table ORDER BY indexname",
            connection);
        read.Parameters.AddWithValue("table", table);
        return await ReadStringsAsync(read, cancellationToken);
    }

    private async Task<IReadOnlyList<string>> StringsAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(sql, connection);
        return await ReadStringsAsync(read, cancellationToken);
    }

    private static async Task<IReadOnlyList<string>> ReadStringsAsync(NpgsqlCommand read, CancellationToken cancellationToken)
    {
        var values = new List<string>();
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            values.Add(rows.GetString(0));
        }

        return values;
    }
}

/// <summary>A table's <c>company_id</c>: whether it is NOT NULL, and its type's name (<c>uuid</c>).</summary>
public sealed record CompanyIdColumn(bool NotNull, string TypeName);

/// <summary>An index and its key columns in order; empty for an expression-only index.</summary>
public sealed record TableIndex(string Table, string Index, IReadOnlyList<string> Columns);

public sealed record TableRowSecurity(string Table, bool Enabled, bool Forced);

public sealed record RowPolicy(string Table, string Name, string? Using, string? WithCheck);

/// <summary>A column as the database declares it: <c>format_type</c>'s spelling of its type, and its nullability.</summary>
public sealed record TableColumn(string Table, string Column, string StoreType, bool Nullable);
