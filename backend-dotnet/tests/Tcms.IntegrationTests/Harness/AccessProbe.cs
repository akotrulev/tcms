using System.Data.Common;
using System.Text.Json;
using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the membership, invitation, grant and audit rows the people-and-access tests assert on (plan 026 Q3), as
/// <c>tcms_owner</c> on the target's database — the Java tests read them through their repositories. Every read of a
/// company-owned row runs in a transaction set to that company, so RLS is in force and an empty answer is a real one.
/// </summary>
public sealed class AccessProbe(string ownerConnectionString)
{
    public async Task<MembershipRow?> MembershipAsync(Guid companyId, Guid userId, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            "SELECT status, display_name, accepted_at FROM company_membership WHERE company_id = @company AND user_id = @user",
            async reader => new MembershipRow(
                StateOf(await reader.GetFieldValueAsync<string>(0, cancellationToken)),
                await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.IsDBNullAsync(2, cancellationToken) ? null : await reader.GetFieldValueAsync<DateTimeOffset>(2, cancellationToken)),
            cancellationToken,
            ("company", companyId),
            ("user", userId));
        return rows.SingleOrDefault();
    }

    public async Task<AccountRow> AccountAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            null,
            "SELECT status, password_hash, permission_version FROM app_user WHERE id = @user",
            async reader => new AccountRow(
                await reader.GetFieldValueAsync<string>(0, cancellationToken),
                await reader.IsDBNullAsync(1, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.GetFieldValueAsync<int>(2, cancellationToken)),
            cancellationToken,
            ("user", userId));
        return rows.Single();
    }

    /// <summary>The ids of <paramref name="userId"/>'s invitations to <paramref name="companyId"/> that are not consumed.</summary>
    public Task<IReadOnlyList<Guid>> OutstandingInvitationIdsAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            """
            SELECT id FROM membership_invitation
             WHERE company_id = @company AND user_id = @user AND consumed_at IS NULL ORDER BY created_at
            """,
            reader => reader.GetFieldValueAsync<Guid>(0, cancellationToken),
            cancellationToken,
            ("company", companyId),
            ("user", userId));

    /// <summary>The stored digests of <paramref name="userId"/>'s outstanding invitations to <paramref name="companyId"/>.</summary>
    public Task<IReadOnlyList<string>> OutstandingInvitationHashesAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT token_hash FROM membership_invitation WHERE company_id = @company AND user_id = @user AND consumed_at IS NULL",
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("company", companyId),
            ("user", userId));

    /// <summary><paramref name="userId"/>'s grants in <paramref name="companyId"/>, the membership baseline left out.</summary>
    public Task<IReadOnlyList<Guid>> GrantIdsOfAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT id FROM role_assignment WHERE user_id = @user AND role_id <> @baseline ORDER BY granted_at",
            reader => reader.GetFieldValueAsync<Guid>(0, cancellationToken),
            cancellationToken,
            ("user", userId),
            ("baseline", RoleIds.CompanyMember));

    /// <summary>Every <c>role_assignment</c> row in <paramref name="companyId"/>, the baselines included.</summary>
    public Task<long> GrantCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM role_assignment", cancellationToken);

    /// <summary>
    /// Every <c>instance_role_assignment</c> row the product wrote: compare deltas only. The table is the one every class
    /// shares, so the rows <see cref="Seed"/> writes are stamped <c>epoch</c> and left out, or a fixture seeding an operator
    /// beside this one would move the delta.
    /// </summary>
    public Task<long> InstanceGrantCountAsync(CancellationToken cancellationToken) =>
        ScalarAsync<long>(null, "SELECT count(*) FROM instance_role_assignment WHERE granted_at <> 'epoch'", cancellationToken);

    public Task<bool> GrantExistsAsync(Guid companyId, Guid assignmentId, CancellationToken cancellationToken) =>
        ScalarAsync<bool>(
            companyId, "SELECT EXISTS (SELECT 1 FROM role_assignment WHERE id = @id)", cancellationToken, ("id", assignmentId));

    /// <summary>The membership baseline grant <paramref name="userId"/> holds — never on the wire, so read directly.</summary>
    public Task<Guid> BaselineGrantIdAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        ScalarAsync<Guid>(
            companyId,
            "SELECT id FROM role_assignment WHERE role_id = @baseline AND user_id = @user",
            cancellationToken,
            ("baseline", RoleIds.CompanyMember),
            ("user", userId));

    public Task<long> BaselineGrantCountAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(
            companyId,
            "SELECT count(*) FROM role_assignment WHERE role_id = @baseline AND user_id = @user",
            cancellationToken,
            ("baseline", RoleIds.CompanyMember),
            ("user", userId));

    /// <summary><paramref name="companyId"/>'s audit rows recorded as <paramref name="action"/>, newest first.</summary>
    public Task<IReadOnlyList<AuditRow>> AuditRowsAsync(Guid companyId, string action, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            """
            SELECT actor_user_id, target_ids, project_id, changes::text, actor_token_id
              FROM audit_event WHERE action = @action ORDER BY occurred_at DESC, id DESC
            """,
            async reader => new AuditRow(
                await reader.IsDBNullAsync(0, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.GetFieldValueAsync<Guid[]>(1, cancellationToken),
                await reader.IsDBNullAsync(2, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(2, cancellationToken),
                ChangesOf(await reader.IsDBNullAsync(3, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(3, cancellationToken)),
                await reader.IsDBNullAsync(4, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(4, cancellationToken)),
            cancellationToken,
            ("action", action));

    /// <summary>Whether <paramref name="teamId"/> exists in <paramref name="companyId"/>.</summary>
    public Task<bool> TeamExistsAsync(Guid companyId, Guid teamId, CancellationToken cancellationToken) =>
        ScalarAsync<bool>(companyId, "SELECT EXISTS (SELECT 1 FROM team WHERE id = @id)", cancellationToken, ("id", teamId));

    /// <summary>How many teams <paramref name="companyId"/> has.</summary>
    public Task<long> TeamCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM team", cancellationToken);

    /// <summary><paramref name="teamId"/>'s membership rows, oldest first.</summary>
    public Task<IReadOnlyList<TeamMembershipRow>> TeamMembershipsAsync(Guid companyId, Guid teamId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT user_id, is_lead, joined_at FROM team_membership WHERE team_id = @team ORDER BY joined_at, user_id",
            async reader => new TeamMembershipRow(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.GetFieldValueAsync<bool>(1, cancellationToken),
                await reader.GetFieldValueAsync<DateTimeOffset>(2, cancellationToken)),
            cancellationToken,
            ("team", teamId));

    /// <summary>How many role grants name <paramref name="teamId"/> as their subject.</summary>
    public Task<long> TeamGrantCountAsync(Guid companyId, Guid teamId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM role_assignment WHERE team_id = @team", cancellationToken, ("team", teamId));

    private static IReadOnlyDictionary<string, string> ChangesOf(string? changes)
    {
        if (changes is null)
        {
            return new Dictionary<string, string>();
        }

        using var document = JsonDocument.Parse(changes);
        return document.RootElement.EnumerateObject().ToDictionary(
            entry => entry.Name,
            entry => entry.Value.ValueKind == JsonValueKind.String ? entry.Value.GetString() ?? string.Empty : entry.Value.GetRawText());
    }

    private static MembershipState StateOf(string status) => status switch
    {
        "ACTIVE" => MembershipState.Active,
        "INVITED" => MembershipState.Invited,
        "REMOVED" => MembershipState.Removed,
        _ => throw new InvalidOperationException($"'{status}' is not a membership status."),
    };

    private async Task<T> ScalarAsync<T>(
        Guid? companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        var rows = await ReadAsync(companyId, sql, reader => reader.GetFieldValueAsync<T>(0, cancellationToken), cancellationToken, parameters);
        return rows.Single();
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
