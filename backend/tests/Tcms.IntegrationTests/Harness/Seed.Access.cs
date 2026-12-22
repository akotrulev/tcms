namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the people-and-access tests stand on (plan 026 Q3): named companies and projects, invitations, lead team
/// members, named API tokens and audit acts. The Java tests saved these through their entities and
/// <c>AuditEvent.record</c>; this writes the rows those leave, so the fixture stands on either backend.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A company called <paramref name="displayName"/>, the name the invitation mail announces.</summary>
    public async Task<Guid> NamedCompanyAsync(string displayName, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await ExecuteAsync(
            """
            INSERT INTO company (id, slug, display_name, time_enabled, staffing_enabled, clients_enabled, billing_enabled)
            VALUES (@id, @slug, @name, true, true, true, true)
            """,
            cancellationToken,
            ("id", id),
            ("slug", $"seed-{id:N}"),
            ("name", displayName));
        return id;
    }

    /// <summary>A project in <paramref name="companyId"/> keyed <paramref name="key"/> and called <paramref name="name"/>.</summary>
    public async Task<Guid> NamedProjectAsync(Guid companyId, string key, string name, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            "INSERT INTO project (id, company_id, key, name, color) VALUES (@id, @company, @key, @name, 'project-1')",
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("key", key),
            ("name", name));
        return id;
    }

    /// <summary>
    /// An ACTIVE account named <paramref name="label"/>, at a fresh address, with no password, and its ACTIVE membership
    /// of <paramref name="companyId"/> under <paramref name="displayName"/>.
    /// </summary>
    public async Task<Guid> ActiveMemberAsync(Guid companyId, string label, string displayName, CancellationToken cancellationToken)
    {
        var userId = await LabelledAccountAsync(label, cancellationToken);
        await MembershipAsync(companyId, userId, displayName, MembershipState.Active, cancellationToken);
        return userId;
    }

    /// <summary>
    /// What <c>provision-company</c> leaves in <paramref name="companyId"/> before it issues the invitation: the
    /// administrator INVITED with no password at a fresh address, the INVITED membership under
    /// <paramref name="displayName"/>, the Company Admin grant and the baseline — and no invitation.
    /// </summary>
    public async Task<SeededAccount> UninvitedAdminAsync(Guid companyId, string displayName, CancellationToken cancellationToken)
    {
        var email = $"invited-{ids.NewId():N}@seed.example.test";
        var userId = await InvitedAccountAsync(email, displayName, cancellationToken);
        await MembershipAsync(companyId, userId, displayName, MembershipState.Invited, cancellationToken);
        await CompanyGrantAsync(companyId, RoleIds.CompanyAdmin, userId, cancellationToken);
        await CompanyReadBaselineAsync(companyId, cancellationToken);
        return new SeededAccount(companyId, userId, email, string.Empty);
    }

    /// <summary>
    /// A second company that has invited the existing account <paramref name="userId"/> to administer it: the INVITED
    /// membership under <paramref name="displayName"/>, the Company Admin grant, the baseline, and an invitation
    /// redeemable with <paramref name="invitation"/> — what provisioning a second company for a known address leaves.
    /// </summary>
    /// <returns>The second company's id.</returns>
    public async Task<Guid> CompanyInvitingAsync(
        Guid userId, string displayName, MintedSecret invitation, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        var companyId = await CompanyAsync(cancellationToken);
        await MembershipAsync(companyId, userId, displayName, MembershipState.Invited, cancellationToken);
        await CompanyGrantAsync(companyId, RoleIds.CompanyAdmin, userId, cancellationToken);
        await CompanyReadBaselineAsync(companyId, cancellationToken);
        await InvitationAsync(companyId, userId, invitation, expiresAt, cancellationToken);
        return companyId;
    }

    /// <summary>
    /// An outstanding invitation for <paramref name="userId"/>'s membership of <paramref name="companyId"/>, redeemable
    /// with <paramref name="secret"/> until <paramref name="expiresAt"/> — the row <c>InvitationService.issueIfPending</c>
    /// leaves.
    /// </summary>
    public async Task<Guid> InvitationAsync(
        Guid companyId, Guid userId, MintedSecret secret, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(secret);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO membership_invitation (id, company_id, user_id, token_hash, expires_at)
            VALUES (@id, @company, @user, @hash, @expires)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("user", userId),
            ("hash", secret.Hash),
            ("expires", expiresAt));
        return id;
    }

    /// <summary>Backdates <paramref name="userId"/>'s outstanding invitation to <paramref name="expiresAt"/>.</summary>
    public Task ExpireInvitationAsync(Guid companyId, Guid userId, DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE membership_invitation SET expires_at = @expires
             WHERE company_id = @company AND user_id = @user AND consumed_at IS NULL
            """,
            cancellationToken,
            ("expires", expiresAt),
            ("company", companyId),
            ("user", userId));

    /// <summary>Marks the outstanding invitation spent without accepting it; the membership stays INVITED.</summary>
    public Task SpendInvitationAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE membership_invitation SET consumed_at = now()
             WHERE company_id = @company AND user_id = @user AND consumed_at IS NULL
            """,
            cancellationToken,
            ("company", companyId),
            ("user", userId));

    /// <summary>
    /// Forces a membership into <paramref name="state"/> with no acceptance time — the Java tests' owner-level
    /// <c>setMembershipStatus</c>, for states the application has no path to.
    /// </summary>
    public Task ForceMembershipStateAsync(Guid companyId, Guid userId, MembershipState state, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE company_membership SET status = @status, accepted_at = NULL WHERE company_id = @company AND user_id = @user",
            cancellationToken,
            ("status", StatusOf(state)),
            ("company", companyId),
            ("user", userId));

    /// <summary>The account DEACTIVATED, with no <c>pv</c> bump — the Java test's owner-level update.</summary>
    public Task ForceDeactivatedAsync(Guid userId, CancellationToken cancellationToken) =>
        ExecuteAsync("UPDATE app_user SET status = 'DEACTIVATED' WHERE id = @id", cancellationToken, ("id", userId));

    /// <summary>The account last signed in at <paramref name="at"/>, as a sign-in records it.</summary>
    public Task RecordLoginAsync(Guid userId, DateTimeOffset at, CancellationToken cancellationToken) =>
        ExecuteAsync("UPDATE app_user SET last_login_at = @at WHERE id = @id", cancellationToken, ("at", at), ("id", userId));

    /// <summary><paramref name="userId"/> joins <paramref name="teamId"/> as one of its leads.</summary>
    public Task TeamLeadAsync(Guid companyId, Guid teamId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "INSERT INTO team_membership (company_id, team_id, user_id, is_lead) VALUES (@company, @team, @user, true)",
            cancellationToken,
            ("company", companyId),
            ("team", teamId),
            ("user", userId));

    /// <summary>An API token called <paramref name="name"/>, owned by <paramref name="ownerId"/> and bound to <paramref name="projectId"/>.</summary>
    public async Task<Guid> NamedApiTokenAsync(
        Guid companyId, Guid ownerId, Guid roleId, Guid projectId, string name, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO api_token (id, company_id, name, owner_id, role_id, project_id, token_prefix)
            VALUES (@id, @company, @name, @owner, @role, @project, 'tcms_seeded')
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("name", name),
            ("owner", ownerId),
            ("role", roleId),
            ("project", projectId));
        return id;
    }

    /// <summary>One act in <paramref name="act"/>'s company, as <c>AuditEvent.record</c> writes it: one fresh target, no changes.</summary>
    public async Task<Guid> AuditActAsync(AuditAct act, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(act);
        var id = ids.NewId();
        await InCompanyAsync(
            act.CompanyId,
            """
            INSERT INTO audit_event (id, company_id, project_id, actor_user_id, actor_token_id, action, target_type, target_ids, occurred_at)
            VALUES (@id, @company, @project, @actor, @token, @action, 'TestCase', @targets, @at)
            """,
            cancellationToken,
            ("id", id),
            ("company", act.CompanyId),
            ("project", act.ProjectId is { } project ? project : DBNull.Value),
            ("actor", act.ActorUserId is { } actor ? actor : DBNull.Value),
            ("token", act.ActorTokenId is { } token ? token : DBNull.Value),
            ("action", act.Action),
            ("targets", new[] { ids.NewId() }),
            ("at", act.OccurredAt));
        return id;
    }
}
