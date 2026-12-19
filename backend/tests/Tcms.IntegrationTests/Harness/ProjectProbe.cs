using System.Data.Common;
using System.Text.RegularExpressions;
using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the project rows the project tests assert on (plan 026 Q5) as <c>tcms_owner</c> on the target's database —
/// what the Java tests read through their repositories or the superuser. Every read of a company-owned row runs in a
/// transaction set to that company, so RLS is in force and an empty answer is a real one.
/// </summary>
public sealed partial class ProjectProbe(string ownerConnectionString)
{
    /// <summary><c>project.archived_at</c>: the column the archive endpoint writes, read rather than taken from its answer.</summary>
    public async Task<DateTimeOffset?> ArchivedAtAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            "SELECT archived_at FROM project WHERE id = @project",
            async reader => await reader.IsDBNullAsync(0, cancellationToken)
                ? (DateTimeOffset?)null
                : await reader.GetFieldValueAsync<DateTimeOffset>(0, cancellationToken),
            cancellationToken,
            ("project", projectId));
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"project {projectId} does not exist in {companyId}");
    }

    /// <summary><c>project.color</c> as stored — a token name, <c>project-1</c> … <c>project-8</c>.</summary>
    public Task<string> ColorAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        ScalarAsync<string>(companyId, "SELECT color FROM project WHERE id = @project", cancellationToken, ("project", projectId));

    /// <summary>How many projects <paramref name="companyId"/> holds.</summary>
    public Task<long> ProjectCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM project", cancellationToken);

    /// <summary>
    /// The audit actions recorded on <paramref name="projectId"/>, oldest first; rows of one instant (the .NET host's
    /// clock is a fake that need not move) fall back to the order their transactions wrote them.
    /// </summary>
    public Task<IReadOnlyList<string>> AuditActionsAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT action FROM audit_event WHERE project_id = @project ORDER BY occurred_at, xmin::text::bigint",
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("project", projectId));

    /// <summary>The <c>target_type</c> of every audit row recorded as <paramref name="action"/>.</summary>
    public Task<IReadOnlyList<string>> AuditTargetTypesAsync(Guid companyId, string action, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT target_type FROM audit_event WHERE action = @action",
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("action", action));

    /// <summary><paramref name="projectId"/>'s next unreserved issue number; null when it has no counter row.</summary>
    public async Task<long?> KeyCounterNextValueAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            "SELECT next_value FROM project_key_sequence WHERE project_id = @project",
            reader => reader.GetFieldValueAsync<long>(0, cancellationToken),
            cancellationToken,
            ("project", projectId));
        return rows.Count == 0 ? null : rows[0];
    }

    /// <summary>
    /// How many rows of <paramref name="table"/> belong to <paramref name="projectId"/> — one of the tables
    /// <c>tcms_seed_project_defaults</c> writes, named by the test as a literal.
    /// </summary>
    public Task<long> RowsInProjectAsync(Guid companyId, string table, Guid projectId, CancellationToken cancellationToken)
    {
        if (!TableName().IsMatch(table))
        {
            throw new ArgumentException($"'{table}' is not a table name.", nameof(table));
        }

        return ScalarAsync<long>(
            companyId, $"SELECT count(*) FROM {table} WHERE project_id = @project", cancellationToken, ("project", projectId));
    }

    /// <summary>
    /// The id of the dimension keyed <paramref name="key"/> that <paramref name="projectId"/> offers: its own (Feature) or
    /// the company's (Test Type, Test Level, Execution Phase), as the seed functions wrote them.
    /// </summary>
    public Task<Guid> DimensionIdAsync(Guid companyId, Guid projectId, string key, CancellationToken cancellationToken) =>
        ScalarAsync<Guid>(
            companyId,
            "SELECT id FROM classification_dimension WHERE key = @key AND (project_id = @project OR project_id IS NULL)",
            cancellationToken,
            ("key", key),
            ("project", projectId));

    /// <summary>The live value called <paramref name="name"/> in dimension <paramref name="dimensionId"/>.</summary>
    public Task<Guid> ValueIdAsync(Guid companyId, Guid dimensionId, string name, CancellationToken cancellationToken) =>
        ScalarAsync<Guid>(
            companyId,
            "SELECT id FROM classification_value WHERE dimension_id = @dimension AND name = @name AND deleted_at IS NULL",
            cancellationToken,
            ("dimension", dimensionId),
            ("name", name));

    /// <summary>
    /// The roles the catalogue grants <c>project:create</c> without <c>project:read</c>: whoever holds one could create a
    /// project they cannot see. Reference data, outside every company.
    /// </summary>
    public Task<IReadOnlyList<string>> RolesThatCreateWithoutReadingAsync(CancellationToken cancellationToken) =>
        ReadAsync(
            null,
            """
            SELECT r.name
              FROM role r
              JOIN role_permission rp ON rp.role_id = r.id
             WHERE rp.permission_key = 'project:create'
               AND NOT EXISTS (
                   SELECT 1 FROM role_permission rp2 WHERE rp2.role_id = r.id AND rp2.permission_key = 'project:read')
            """,
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken);

    /// <summary>How many roles the catalogue grants <c>project:create</c> — what makes the sweep above compare something.</summary>
    public async Task<long> RolesThatCreateAsync(CancellationToken cancellationToken) =>
        (await ReadAsync(
            null,
            "SELECT count(*) FROM role_permission WHERE permission_key = 'project:create'",
            reader => reader.GetFieldValueAsync<long>(0, cancellationToken),
            cancellationToken)).Single();

    [GeneratedRegex("^[a-z_]+$")]
    private static partial Regex TableName();

    private async Task<T> ScalarAsync<T>(
        Guid? companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        var rows = await ReadAsync(companyId, sql, reader => reader.GetFieldValueAsync<T>(0, cancellationToken), cancellationToken, parameters);
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"expected one row, read {rows.Count}: {sql}");
    }

    private async Task<IReadOnlyList<T>> ReadAsync<T>(
        Guid? companyId,
        string sql,
        Func<DbDataReader, Task<T>> read,
        CancellationToken cancellationToken,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var company = new NpgsqlCommand(
                         "SELECT set_config('app.current_company', @company, true)", connection, transaction))
        {
            company.Parameters.AddWithValue("company", companyId?.ToString("D") ?? string.Empty);
            await company.ExecuteNonQueryAsync(cancellationToken);
        }

        var rows = new List<T>();
        await using (var command = new NpgsqlCommand(sql, connection, transaction))
        {
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(await read(reader));
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return rows;
    }
}
