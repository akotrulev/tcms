using System.Data.Common;
using System.Text.Json;
using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads what the operator verbs wrote (plan 026 Q7), where the Java tests read their repositories or ran raw SQL. A
/// company-owned read runs as <c>tcms_owner</c> in a transaction set to that company, so RLS is in force and an empty
/// answer is a real one; <see cref="ClassificationValuesSeenFromAsync"/> reads as <c>tcms_app</c>, the Java's own
/// cross-company check. The secrets the export must never carry are read as the superuser, as the Java test did.
/// </summary>
public sealed class ProvisioningProbe(PostgresFixture postgres)
{
    public async Task<CompanyRow?> CompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        (await ReadAsync(
            postgres.OwnerConnectionString,
            null,
            "SELECT slug, display_name, status FROM company WHERE id = @id",
            async reader => new CompanyRow(
                await reader.GetFieldValueAsync<string>(0, cancellationToken),
                await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.GetFieldValueAsync<string>(2, cancellationToken)),
            cancellationToken,
            ("id", companyId))).SingleOrDefault();

    public async Task<bool> CompanyExistsAsync(string slug, CancellationToken cancellationToken) =>
        (await ReadAsync(
            postgres.OwnerConnectionString,
            null,
            "SELECT EXISTS (SELECT 1 FROM company WHERE slug = @slug)",
            reader => reader.GetFieldValueAsync<bool>(0, cancellationToken),
            cancellationToken,
            ("slug", slug))).Single();

    /// <summary>The company-level dimensions' keys, by position.</summary>
    public Task<IReadOnlyList<string>> CompanyDimensionKeysAsync(Guid companyId, CancellationToken cancellationToken) =>
        StringsAsync(companyId, "SELECT key FROM classification_dimension WHERE project_id IS NULL ORDER BY position, key", cancellationToken);

    public Task<IReadOnlyList<string>> ProjectDimensionKeysAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        StringsAsync(companyId, "SELECT key FROM classification_dimension WHERE project_id = @project ORDER BY key", cancellationToken, ("project", projectId));

    public Task<IReadOnlyList<string>> CaseStatusNamesAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        StringsAsync(companyId, "SELECT name FROM case_status WHERE project_id = @project ORDER BY name", cancellationToken, ("project", projectId));

    public Task<long> ClassificationValueCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM classification_value", cancellationToken);

    public Task<long> DefaultConfigurationCountAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM configuration WHERE project_id = @project AND is_default", cancellationToken, ("project", projectId));

    public Task<IReadOnlyList<Guid>> ClassificationValueIdsAsync(Guid companyId, CancellationToken cancellationToken) =>
        ReadAsync(
            postgres.OwnerConnectionString,
            companyId,
            "SELECT id FROM classification_value ORDER BY id",
            reader => reader.GetFieldValueAsync<Guid>(0, cancellationToken),
            cancellationToken);

    /// <summary>
    /// How many of <paramref name="ofCompanyId"/>'s classification values a <c>tcms_app</c> session set to
    /// <paramref name="contextCompanyId"/> sees — zero, if RLS agrees the copies are separate.
    /// </summary>
    public async Task<long> ClassificationValuesSeenFromAsync(Guid contextCompanyId, Guid ofCompanyId, CancellationToken cancellationToken) =>
        (await ReadAsync(
            postgres.AppConnectionString,
            contextCompanyId,
            "SELECT count(*) FROM classification_value WHERE company_id = @of",
            reader => reader.GetFieldValueAsync<long>(0, cancellationToken),
            cancellationToken,
            ("of", ofCompanyId))).Single();

    public Task<IReadOnlyList<KeyCounterRow>> KeyCountersAsync(Guid companyId, CancellationToken cancellationToken) =>
        ReadAsync(
            postgres.OwnerConnectionString,
            companyId,
            "SELECT entity_type, prefix, next_value FROM key_sequence ORDER BY entity_type",
            async reader => new KeyCounterRow(
                await reader.GetFieldValueAsync<string>(0, cancellationToken),
                await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.GetFieldValueAsync<long>(2, cancellationToken)),
            cancellationToken);

    /// <summary><paramref name="userId"/>'s own grants in <paramref name="companyId"/>, oldest first.</summary>
    public Task<IReadOnlyList<CompanyGrantRow>> GrantsOfAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        ReadAsync(
            postgres.OwnerConnectionString,
            companyId,
            "SELECT role_id, project_id, company_id, granted_by FROM role_assignment WHERE user_id = @user ORDER BY granted_at, id",
            async reader => new CompanyGrantRow(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.IsDBNullAsync(1, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(1, cancellationToken),
                await reader.GetFieldValueAsync<Guid>(2, cancellationToken),
                await reader.IsDBNullAsync(3, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(3, cancellationToken)),
            cancellationToken,
            ("user", userId));

    /// <summary>The SYSTEM-scope grants <paramref name="userId"/> holds; <c>instance_role_assignment</c> has no RLS.</summary>
    public Task<IReadOnlyList<InstanceGrantRow>> InstanceGrantsOfAsync(Guid userId, CancellationToken cancellationToken) =>
        ReadAsync(
            postgres.OwnerConnectionString,
            null,
            "SELECT role_id, granted_by, granted_at FROM instance_role_assignment WHERE user_id = @user ORDER BY granted_at",
            async reader => new InstanceGrantRow(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.IsDBNullAsync(1, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(1, cancellationToken),
                await reader.GetFieldValueAsync<DateTimeOffset>(2, cancellationToken)),
            cancellationToken,
            ("user", userId));

    /// <summary><paramref name="companyId"/>'s rows in the operator trail, newest first.</summary>
    public Task<IReadOnlyList<InstanceAuditRow>> InstanceAuditEventsAsync(Guid companyId, CancellationToken cancellationToken) =>
        ReadAsync(
            postgres.OwnerConnectionString,
            null,
            """
            SELECT action, target_type, actor_user_id, changes::text
              FROM instance_audit_event WHERE company_id = @company ORDER BY occurred_at DESC, id DESC
            """,
            async reader => new InstanceAuditRow(
                await reader.GetFieldValueAsync<string>(0, cancellationToken),
                await reader.IsDBNullAsync(1, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.IsDBNullAsync(2, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(2, cancellationToken),
                ChangesOf(await reader.IsDBNullAsync(3, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(3, cancellationToken))),
            cancellationToken,
            ("company", companyId));

    /// <summary>
    /// The four credentials an export of <paramref name="companyId"/> must not carry, read past every policy as the Java
    /// test read them: its members' password digest, the API token's lookup digest, its invitation digest, and the
    /// notification channel's ciphertext as hex. A missing one reads as null, which the caller's precondition catches.
    /// </summary>
    public async Task<IReadOnlyList<string?>> CredentialsOfAsync(
        Guid companyId, Guid tokenId, Guid channelId, CancellationToken cancellationToken) =>
    [
        await SuperuserScalarAsync(
            "SELECT u.password_hash FROM app_user u JOIN company_membership m ON m.user_id = u.id WHERE m.company_id = @id LIMIT 1",
            companyId, cancellationToken),
        await SuperuserScalarAsync("SELECT token_hash FROM api_token_lookup WHERE token_id = @id", tokenId, cancellationToken),
        await SuperuserScalarAsync("SELECT token_hash FROM membership_invitation WHERE company_id = @id LIMIT 1", companyId, cancellationToken),
        await SuperuserScalarAsync("SELECT encode(secret, 'hex') FROM notification_channel WHERE id = @id", channelId, cancellationToken),
    ];

    private async Task<string?> SuperuserScalarAsync(string sql, Guid id, CancellationToken cancellationToken) =>
        (await ReadAsync(
            postgres.SuperuserConnectionString,
            null,
            sql,
            async reader => await reader.IsDBNullAsync(0, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("id", id))).SingleOrDefault();

    private static IReadOnlyDictionary<string, string> ChangesOf(string? json)
    {
        if (json is null)
        {
            return new Dictionary<string, string>();
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.EnumerateObject().ToDictionary(
            property => property.Name,
            property => property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() ?? string.Empty : property.Value.GetRawText());
    }

    private Task<IReadOnlyList<string>> StringsAsync(
        Guid companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters) =>
        ReadAsync(postgres.OwnerConnectionString, companyId, sql, reader => reader.GetFieldValueAsync<string>(0, cancellationToken), cancellationToken, parameters);

    private async Task<long> CountAsync(
        Guid companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters) =>
        (await ReadAsync(postgres.OwnerConnectionString, companyId, sql, reader => reader.GetFieldValueAsync<long>(0, cancellationToken), cancellationToken, parameters)).Single();

    private static async Task<IReadOnlyList<T>> ReadAsync<T>(
        string connectionString,
        Guid? companyId,
        string sql,
        Func<DbDataReader, Task<T>> read,
        CancellationToken cancellationToken,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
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

/// <summary>A <c>company</c> row as an operator identifies it.</summary>
public sealed record CompanyRow(string Slug, string DisplayName, string Status);

/// <summary>A <c>key_sequence</c> counter.</summary>
public sealed record KeyCounterRow(string EntityType, string Prefix, long NextValue);

/// <summary>A <c>role_assignment</c> row: a null project is the COMPANY scope.</summary>
public sealed record CompanyGrantRow(Guid RoleId, Guid? ProjectId, Guid CompanyId, Guid? GrantedBy);

/// <summary>An <c>instance_role_assignment</c> row.</summary>
public sealed record InstanceGrantRow(Guid RoleId, Guid? GrantedBy, DateTimeOffset GrantedAt);

/// <summary>An <c>instance_audit_event</c> row; <see cref="Changes"/> holds the top-level entries of its JSON, as text.</summary>
public sealed record InstanceAuditRow(string Action, string? TargetType, Guid? ActorUserId, IReadOnlyDictionary<string, string> Changes);
