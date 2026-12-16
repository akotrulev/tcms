using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the identity rows a test asserts on, as <c>tcms_owner</c> on the target's database — the Java tests read
/// them through their repositories. A read of a company-owned row sets its company in its own transaction.
/// </summary>
public sealed class IdentityProbe(string ownerConnectionString)
{
    /// <summary>The account's <c>pv</c> epoch.</summary>
    public Task<int> PermissionVersionAsync(Guid userId, CancellationToken cancellationToken) =>
        ScalarAsync<int>(null, "SELECT permission_version FROM app_user WHERE id = @id", cancellationToken, ("id", userId));

    /// <summary>The token's <c>last_used_at</c>; null until a request with it is accepted.</summary>
    public async Task<DateTimeOffset?> LastUsedAtAsync(Guid companyId, Guid tokenId, CancellationToken cancellationToken)
    {
        var value = await ScalarAsync<object>(
            companyId, "SELECT last_used_at FROM api_token WHERE id = @id", cancellationToken, ("id", tokenId));
        return value is DateTime at ? new DateTimeOffset(at, TimeSpan.Zero) : null;
    }

    /// <summary>Whether <c>api_token_lookup</c> still holds the digest of <paramref name="secret"/>.</summary>
    public Task<bool> LookupExistsAsync(string secret, CancellationToken cancellationToken) =>
        ScalarAsync<bool>(
            null,
            "SELECT EXISTS (SELECT 1 FROM api_token_lookup WHERE token_hash = @hash)",
            cancellationToken,
            ("hash", SecretMint.HashOf(secret)));

    /// <summary>Every built-in role the catalogue says holds <paramref name="permissionKey"/>, by name.</summary>
    public async Task<IReadOnlyList<RoleRow>> RolesHoldingAsync(string permissionKey, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT r.id, r.name, r.scope
              FROM role r
              JOIN role_permission rp ON rp.role_id = r.id
             WHERE r.built_in AND rp.permission_key = @key
             ORDER BY r.name
            """,
            connection);
        command.Parameters.AddWithValue("key", permissionKey);
        var rows = new List<RoleRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new RoleRow(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.GetFieldValueAsync<string>(2, cancellationToken)));
        }

        return rows;
    }

    private async Task<T> ScalarAsync<T>(
        Guid? companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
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

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var result = await command.ExecuteScalarAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result is null or DBNull ? default! : (T)result;
    }
}
