using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The identity rows the sign-in, session, token and permission tests stand on (plan 026 Q1), written as
/// <c>tcms_owner</c> with each company-owned insert in its own company (see <see cref="Seed"/>). Where the Java
/// test provisioned through <c>CompanyProvisioningService</c> and accepted through <c>InvitationService</c>, this
/// writes the rows those two leave behind, so the same fixture stands on either backend.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A company provisioned already SUSPENDED.</summary>
    public async Task<Guid> SuspendedCompanyAsync(CancellationToken cancellationToken)
    {
        var id = await CompanyAsync(cancellationToken);
        await ExecuteAsync("UPDATE company SET status = 'SUSPENDED' WHERE id = @id", cancellationToken, ("id", id));
        return id;
    }

    /// <summary>
    /// An ACTIVE account at <paramref name="email"/>, its instance-wide name <paramref name="canonicalName"/>. With a
    /// <paramref name="password"/> it signs in (a <c>{bcrypt}</c> hash at the cheapest cost the sign-in accepts);
    /// without one it has no password.
    /// </summary>
    public async Task<Guid> AccountAsync(string email, string canonicalName, string? password, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await ExecuteAsync(
            """
            INSERT INTO app_user (id, email, canonical_name, password_hash, status)
            VALUES (@id, @email, @name, @hash, 'ACTIVE')
            """,
            cancellationToken,
            ("id", id),
            ("email", email),
            ("name", canonicalName),
            ("hash", password is null ? DBNull.Value : "{bcrypt}" + BCrypt.Net.BCrypt.HashPassword(password, workFactor: 4)));
        return id;
    }

    /// <summary>An ACTIVE account with no password, named <paramref name="label"/>, at a fresh address.</summary>
    public Task<Guid> LabelledAccountAsync(string label, CancellationToken cancellationToken) =>
        AccountAsync($"{label}-{ids.NewId():N}@seed.example.test", label, null, cancellationToken);

    /// <summary>An account invited and never activated: no password, status INVITED.</summary>
    public async Task<Guid> InvitedAccountAsync(string email, string canonicalName, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await ExecuteAsync(
            "INSERT INTO app_user (id, email, canonical_name) VALUES (@id, @email, @name)",
            cancellationToken,
            ("id", id),
            ("email", email),
            ("name", canonicalName));
        return id;
    }

    /// <summary>A membership of <paramref name="userId"/> in <paramref name="companyId"/> under <paramref name="displayName"/>.</summary>
    public Task MembershipAsync(
        Guid companyId, Guid userId, string displayName, MembershipState state, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO company_membership (company_id, user_id, display_name, status, accepted_at)
            VALUES (@company, @user, @name, @status, CASE WHEN @status = 'INVITED' THEN NULL ELSE now() END)
            """,
            cancellationToken,
            ("company", companyId),
            ("user", userId),
            ("name", displayName),
            ("status", StatusOf(state)));

    /// <summary>A COMPANY-scope grant of <paramref name="roleId"/> to <paramref name="userId"/>.</summary>
    public async Task<Guid> CompanyGrantAsync(Guid companyId, Guid roleId, Guid userId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            "INSERT INTO role_assignment (id, company_id, role_id, user_id) VALUES (@id, @company, @role, @user)",
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("role", roleId),
            ("user", userId));
        return id;
    }

    /// <summary>A PROJECT-scope grant of <paramref name="roleId"/> to <paramref name="userId"/> on <paramref name="projectId"/>.</summary>
    public async Task<Guid> ProjectGrantAsync(
        Guid companyId, Guid roleId, Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO role_assignment (id, company_id, role_id, user_id, project_id)
            VALUES (@id, @company, @role, @user, @project)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("role", roleId),
            ("user", userId),
            ("project", projectId));
        return id;
    }

    /// <summary>A PROJECT-scope grant of <paramref name="roleId"/> to team <paramref name="teamId"/> on <paramref name="projectId"/>.</summary>
    public async Task<Guid> TeamProjectGrantAsync(
        Guid companyId, Guid roleId, Guid teamId, Guid projectId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO role_assignment (id, company_id, role_id, team_id, project_id)
            VALUES (@id, @company, @role, @team, @project)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("role", roleId),
            ("team", teamId),
            ("project", projectId));
        return id;
    }

    /// <summary>A team in <paramref name="companyId"/>.</summary>
    public async Task<Guid> TeamAsync(Guid companyId, string name, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            "INSERT INTO team (id, company_id, name) VALUES (@id, @company, @name)",
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("name", name));
        return id;
    }

    /// <summary>A team in <paramref name="companyId"/> placed under <paramref name="parentTeamId"/>.</summary>
    public async Task<Guid> ChildTeamAsync(Guid companyId, string name, Guid parentTeamId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            "INSERT INTO team (id, company_id, name, parent_team_id) VALUES (@id, @company, @name, @parent)",
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("name", name),
            ("parent", parentTeamId));
        return id;
    }

    /// <summary>Deletes the grant <paramref name="assignmentId"/> — the Java tests' owner-level revoke, with no audit.</summary>
    public Task DeleteGrantAsync(Guid companyId, Guid assignmentId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "DELETE FROM role_assignment WHERE id = @id",
            cancellationToken,
            ("id", assignmentId));

    /// <summary><paramref name="userId"/> joins <paramref name="teamId"/>, not as its lead.</summary>
    public Task TeamMemberAsync(Guid companyId, Guid teamId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "INSERT INTO team_membership (company_id, team_id, user_id) VALUES (@company, @team, @user)",
            cancellationToken,
            ("company", companyId),
            ("team", teamId),
            ("user", userId));

    /// <summary>Instance Admin for <paramref name="userId"/>: a SYSTEM grant, outside every company.</summary>
    public Task InstanceAdminAsync(Guid userId, CancellationToken cancellationToken) =>
        ExecuteAsync(
            "INSERT INTO instance_role_assignment (id, role_id, user_id, granted_at) VALUES (@id, @role, @user, 'epoch')",
            cancellationToken,
            ("id", ids.NewId()),
            ("role", RoleIds.InstanceAdmin),
            ("user", userId));

    /// <summary>
    /// <c>tcms_grant_company_read_baseline</c>, exactly as provisioning and invitation acceptance run it: every
    /// member of <paramref name="companyId"/> without the baseline gets it.
    /// </summary>
    /// <returns>The grants it wrote.</returns>
    public Task<int> CompanyReadBaselineAsync(Guid companyId, CancellationToken cancellationToken) =>
        InCompanyScalarAsync<int>(
            companyId,
            "SELECT tcms_grant_company_read_baseline(@company)",
            cancellationToken,
            ("company", companyId));

    /// <summary>
    /// What <c>provision-company</c> and redeeming its invitation leave: a company, its administrator ACTIVE with
    /// <paramref name="password"/>, the Company Admin grant and the baseline. Provisioning gives the account and the
    /// membership the same name, <paramref name="displayName"/>, so this does too.
    /// </summary>
    public async Task<SeededAccount> ProvisionedAdminAsync(string displayName, string password, CancellationToken cancellationToken)
    {
        var companyId = await CompanyAsync(cancellationToken);
        var email = $"admin-{ids.NewId():N}@seed.example.test";
        var userId = await AccountAsync(email, displayName, password, cancellationToken);
        await MembershipAsync(companyId, userId, displayName, MembershipState.Active, cancellationToken);
        await CompanyGrantAsync(companyId, RoleIds.CompanyAdmin, userId, cancellationToken);
        await CompanyReadBaselineAsync(companyId, cancellationToken);
        return new SeededAccount(companyId, userId, email, password);
    }

    /// <summary>
    /// What <c>provision-company</c> alone leaves: the administrator INVITED, with no password, a pending invitation
    /// redeemable with <paramref name="invitation"/>'s secret.
    /// </summary>
    public async Task<SeededAccount> PendingAdminAsync(
        string displayName, MintedSecret invitation, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        var companyId = await CompanyAsync(cancellationToken);
        var email = $"pending-{ids.NewId():N}@seed.example.test";
        var userId = await InvitedAccountAsync(email, displayName, cancellationToken);
        await MembershipAsync(companyId, userId, displayName, MembershipState.Invited, cancellationToken);
        await CompanyGrantAsync(companyId, RoleIds.CompanyAdmin, userId, cancellationToken);
        await CompanyReadBaselineAsync(companyId, cancellationToken);
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO membership_invitation (id, company_id, user_id, token_hash, expires_at)
            VALUES (@id, @company, @user, @hash, @expires)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("user", userId),
            ("hash", invitation.Hash),
            ("expires", expiresAt));
        return new SeededAccount(companyId, userId, email, string.Empty);
    }

    /// <summary>Moves a token's expiry, so a test crosses it without moving the application's shared clock.</summary>
    public Task ExpireApiTokenAsync(Guid companyId, Guid tokenId, DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE api_token SET expires_at = @expires WHERE id = @id",
            cancellationToken,
            ("id", tokenId),
            ("expires", expiresAt));

    /// <summary>
    /// An API token written straight to <c>api_token</c> and <c>api_token_lookup</c> — for the states the issue
    /// endpoint cannot produce: an owner who is not the caller, an expiry in the past.
    /// </summary>
    /// <returns>The token's id.</returns>
    public async Task<Guid> ApiTokenAsync(
        Guid companyId, Guid ownerId, Guid roleId, MintedSecret secret, DateTimeOffset? expiresAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(secret);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO api_token (id, company_id, name, owner_id, role_id, expires_at, token_prefix)
            VALUES (@id, @company, @name, @owner, @role, @expires, @prefix);
            INSERT INTO api_token_lookup (token_hash, token_id, company_id) VALUES (@hash, @id, @company);
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("name", $"seeded {id:N}"),
            ("owner", ownerId),
            ("role", roleId),
            ("expires", expiresAt is { } at ? at : DBNull.Value),
            ("prefix", secret.Prefix),
            ("hash", secret.Hash));
        return id;
    }

    /// <summary>The Java <c>AppUser.deactivate</c>: DEACTIVATED, and the <c>pv</c> epoch bumped.</summary>
    public Task DeactivateAsync(Guid userId, CancellationToken cancellationToken) =>
        ExecuteAsync(
            """
            UPDATE app_user SET status = 'DEACTIVATED', permission_version = permission_version + 1, updated_at = now()
            WHERE id = @id
            """,
            cancellationToken,
            ("id", userId));

    /// <summary>The Java <c>AppUser.revokeSessions</c>: the <c>pv</c> epoch bumped, the account still ACTIVE.</summary>
    public Task RevokeSessionsAsync(Guid userId, CancellationToken cancellationToken) =>
        ExecuteAsync(
            "UPDATE app_user SET permission_version = permission_version + 1 WHERE id = @id",
            cancellationToken,
            ("id", userId));

    /// <summary>The account keeps everything but its password — an SSO-only account.</summary>
    public Task ClearPasswordAsync(Guid userId, CancellationToken cancellationToken) =>
        ExecuteAsync("UPDATE app_user SET password_hash = NULL WHERE id = @id", cancellationToken, ("id", userId));

    public Task MembershipStateAsync(Guid companyId, Guid userId, MembershipState state, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE company_membership SET status = @status WHERE company_id = @company AND user_id = @user",
            cancellationToken,
            ("status", StatusOf(state)),
            ("company", companyId),
            ("user", userId));

    /// <summary>Removes <paramref name="userId"/>'s <c>company:read</c> baseline grant.</summary>
    public Task DeleteCompanyReadBaselineAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "DELETE FROM role_assignment WHERE role_id = @role AND user_id = @user",
            cancellationToken,
            ("role", RoleIds.CompanyMember),
            ("user", userId));

    private static string StatusOf(MembershipState state) => state switch
    {
        MembershipState.Active => "ACTIVE",
        MembershipState.Invited => "INVITED",
        MembershipState.Removed => "REMOVED",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Not a membership state."),
    };

    private async Task ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<T> InCompanyScalarAsync<T>(
        Guid companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var company = new NpgsqlCommand(
                         "SELECT set_config('app.current_company', @company, true)", connection, transaction))
        {
            company.Parameters.AddWithValue("company", companyId.ToString("D"));
            await company.ExecuteNonQueryAsync(cancellationToken);
        }

        T result;
        await using (var command = new NpgsqlCommand(sql, connection, transaction))
        {
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            result = (T)Convert.ChangeType(await command.ExecuteScalarAsync(cancellationToken), typeof(T), System.Globalization.CultureInfo.InvariantCulture)!;
        }

        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
