using Npgsql;
using Tcms.Identity;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the federated-identity rows a test asserts on (plan 026 Q2), as <c>tcms_owner</c> on the target's database —
/// the Java tests read them through their repositories. A company-owned read sets its company in its own transaction;
/// the instance-level tables (<c>sso_login_attempt</c>, <c>social_login_attempt</c>, <c>user_social_identity</c>,
/// <c>app_user</c>) need none.
/// </summary>
public sealed class FederationProbe(string ownerConnectionString)
{
    /// <summary>How many accounts <paramref name="providerId"/> has an identity for.</summary>
    public Task<long> UserIdentityCountAsync(Guid companyId, Guid providerId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(
            companyId, "SELECT count(*) FROM user_identity WHERE provider_id = @provider", cancellationToken, ("provider", providerId));

    /// <summary>Whether an account at <paramref name="email"/> exists, in any state.</summary>
    public Task<bool> AccountExistsAsync(string email, CancellationToken cancellationToken) =>
        ScalarAsync<bool>(
            null, "SELECT EXISTS (SELECT 1 FROM app_user WHERE email = @email)", cancellationToken, ("email", email));

    public Task<bool> SsoLoginAttemptExistsAsync(Guid attemptId, CancellationToken cancellationToken) =>
        ScalarAsync<bool>(
            null, "SELECT EXISTS (SELECT 1 FROM sso_login_attempt WHERE id = @id)", cancellationToken, ("id", attemptId));

    /// <summary>The <c>changes</c> of <paramref name="companyId"/>'s first audit event named <paramref name="action"/>, as text.</summary>
    public Task<string?> AuditChangesAsync(Guid companyId, string action, CancellationToken cancellationToken) =>
        ScalarAsync<string?>(
            companyId,
            "SELECT changes::text FROM audit_event WHERE action = @action ORDER BY occurred_at LIMIT 1",
            cancellationToken,
            ("action", action));

    /// <summary>The account's <c>last_login_at</c>; null until a sign-in stamps it.</summary>
    public async Task<DateTimeOffset?> LastLoginAtAsync(Guid userId, CancellationToken cancellationToken)
    {
        var value = await ScalarAsync<object?>(
            null, "SELECT last_login_at FROM app_user WHERE id = @id", cancellationToken, ("id", userId));
        return value is DateTime at ? new DateTimeOffset(at, TimeSpan.Zero) : null;
    }

    /// <summary>The attempt whose state hashes to <paramref name="stateHash"/>, or null.</summary>
    public async Task<SocialAttemptRow?> SocialAttemptAsync(string stateHash, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT provider, intent, user_id, state_hash, nonce FROM social_login_attempt WHERE state_hash = @hash", connection);
        command.Parameters.AddWithValue("hash", stateHash);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new SocialAttemptRow(
            await reader.GetFieldValueAsync<string>(0, cancellationToken),
            await reader.GetFieldValueAsync<string>(1, cancellationToken),
            await reader.IsDBNullAsync(2, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(2, cancellationToken),
            await reader.GetFieldValueAsync<string>(3, cancellationToken),
            await reader.GetFieldValueAsync<string>(4, cancellationToken));
    }

    /// <summary>The identity <paramref name="subject"/> at <paramref name="provider"/>, or null.</summary>
    public async Task<SocialIdentityRow?> SocialIdentityAsync(
        SocialProviderKey provider, string subject, CancellationToken cancellationToken)
    {
        var rows = await SocialIdentitiesAsync(
            "WHERE provider = @provider AND subject = @subject",
            cancellationToken,
            ("provider", Seed.ProviderName(provider)),
            ("subject", subject));
        return rows.SingleOrDefault();
    }

    /// <summary><paramref name="userId"/>'s identities, oldest link first.</summary>
    public Task<IReadOnlyList<SocialIdentityRow>> SocialIdentitiesOfAsync(Guid userId, CancellationToken cancellationToken) =>
        SocialIdentitiesAsync("WHERE user_id = @user", cancellationToken, ("user", userId));

    private async Task<IReadOnlyList<SocialIdentityRow>> SocialIdentitiesAsync(
        string where, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT user_id, provider, subject, email_at_link, last_login_at FROM user_social_identity {where} ORDER BY linked_at, id",
            connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var rows = new List<SocialIdentityRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new SocialIdentityRow(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.GetFieldValueAsync<string>(2, cancellationToken),
                await reader.IsDBNullAsync(3, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(3, cancellationToken),
                await reader.IsDBNullAsync(4, cancellationToken) ? null : await reader.GetFieldValueAsync<DateTimeOffset>(4, cancellationToken)));
        }

        return rows;
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private async Task<T> ScalarAsync<T>(
        Guid? companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(cancellationToken);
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
