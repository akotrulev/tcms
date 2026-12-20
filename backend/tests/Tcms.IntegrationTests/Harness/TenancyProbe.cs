using System.Data.Common;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads for the isolation tests. A count through a given connection asks what <em>that</em> session can
/// see; everything else is asked of the superuser, past every policy, as ground truth.
/// </summary>
public sealed class TenancyProbe(DbConnectionFactory connections)
{
    /// <summary>How many of <paramref name="ids"/>' audit events <paramref name="connection"/> can see.</summary>
    public static async Task<long> CountAuditEventsAsync(
        NpgsqlConnection connection, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        await using var count = new NpgsqlCommand("SELECT count(*) FROM audit_event WHERE id = ANY(@ids)", connection);
        count.Parameters.AddWithValue("ids", ids.ToArray());
        return (long)(await count.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>Whether <paramref name="connection"/> can see the instance grant <paramref name="id"/>.</summary>
    public static async Task<long> CountInstanceGrantsAsync(
        NpgsqlConnection connection, Guid id, CancellationToken cancellationToken)
    {
        await using var count = new NpgsqlCommand("SELECT count(*) FROM instance_role_assignment WHERE id = @id", connection);
        count.Parameters.AddWithValue("id", id);
        return (long)(await count.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>
    /// How many rows of <paramref name="table"/> <paramref name="connection"/> can see. The name is a literal the
    /// calling test owns, never a value from a request.
    /// </summary>
    public static async Task<long> CountRowsAsync(NpgsqlConnection connection, string table, CancellationToken cancellationToken)
    {
        await using var count = new NpgsqlCommand($"SELECT count(*) FROM {QuotedIdentifier(table)}", connection);
        return (long)(await count.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>How many rows of <paramref name="table"/> belong to <paramref name="companyId"/>, past every policy.</summary>
    public async Task<long> CountCompanyRowsAsSuperuserAsync(string table, Guid companyId, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var count = new NpgsqlCommand($"SELECT count(*) FROM {QuotedIdentifier(table)} WHERE company_id = @company", connection);
        count.Parameters.AddWithValue("company", companyId);
        return (long)(await count.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>The physical connection behind <paramref name="connection"/> and the company its session carries.</summary>
    public static async Task<ConnectionSession> SessionAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var read = connection.CreateCommand();
        read.CommandText = "SELECT pg_backend_pid(), coalesce(current_setting('app.current_company', true), '')";
        await using var row = await read.ExecuteReaderAsync(cancellationToken);
        await row.ReadAsync(cancellationToken);
        return new ConnectionSession(row.GetInt32(0), row.GetString(1));
    }

    /// <summary>How many of <paramref name="ids"/>' audit events exist, past every policy.</summary>
    public async Task<long> CountAuditEventsAsSuperuserAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        return await CountAuditEventsAsync(connection, ids, cancellationToken);
    }

    public async Task<RoleAttributes> RoleAttributesAsync(string role, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            "SELECT rolsuper, rolbypassrls FROM pg_roles WHERE rolname = @role", connection);
        read.Parameters.AddWithValue("role", role);
        await using var row = await read.ExecuteReaderAsync(cancellationToken);
        return await row.ReadAsync(cancellationToken)
            ? new RoleAttributes(row.GetBoolean(0), row.GetBoolean(1))
            : throw new InvalidOperationException($"Role {role} does not exist.");
    }

    /// <summary>Every relation in <c>public</c> (tables, views, sequences) owned by <paramref name="role"/>.</summary>
    public Task<IReadOnlyList<string>> RelationsOwnedByAsync(string role, CancellationToken cancellationToken) =>
        RelationsAsync("= @role", role, cancellationToken);

    /// <summary>Every relation in <c>public</c> owned by anyone but <paramref name="role"/>, as <c>name -> owner</c>.</summary>
    public Task<IReadOnlyList<string>> RelationsNotOwnedByAsync(string role, CancellationToken cancellationToken) =>
        RelationsAsync("<> @role", role, cancellationToken);

    /// <summary>Every table in <c>public</c> with row-level security enabled, read from <c>pg_class</c>.</summary>
    public async Task<IReadOnlyList<string>> RowSecurityTablesAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
             WHERE c.relrowsecurity AND n.nspname = 'public' ORDER BY c.relname
            """,
            connection);
        return await ReadStringsAsync(read, cancellationToken);
    }

    public async Task<JournalState> JournalAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            $"""
             SELECT pg_get_userbyid(c.relowner), (SELECT count(*) FROM public.{TcmsMigrator.JournalTable})
               FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
              WHERE n.nspname = 'public' AND c.relname = '{TcmsMigrator.JournalTable}'
             """,
            connection);
        await using var row = await read.ExecuteReaderAsync(cancellationToken);
        await row.ReadAsync(cancellationToken);
        return new JournalState(row.GetString(0), row.GetInt64(1));
    }

    private async Task<IReadOnlyList<string>> RelationsAsync(string ownerComparison, string role, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            $"""
             SELECT c.relname || ' -> ' || pg_get_userbyid(c.relowner)
               FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
              WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p', 'v', 'm', 'S')
                AND pg_get_userbyid(c.relowner) {ownerComparison}
              ORDER BY c.relname
             """,
            connection);
        read.Parameters.AddWithValue("role", role);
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

    private static string QuotedIdentifier(string table) =>
        table.All(character => char.IsAsciiLetterLower(character) || character == '_')
            ? $"\"{table}\""
            : throw new ArgumentException($"'{table}' is not a plain table name.", nameof(table));
}
