using Tcms.Identity;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The federated-identity rows the SSO, directory and social tests stand on (plan 026 Q2). A provider is written
/// straight to <c>identity_provider</c>, as the Java tests wrote it through the repository: registering through the API
/// forces <c>enabled = false</c> and refuses a test double's URL, and the endpoint would be a second subject in a test
/// about signing in.
/// </summary>
public sealed partial class Seed
{
    /// <summary>
    /// An OIDC provider in <paramref name="companyId"/> at <paramref name="issuerUri"/> for client
    /// <paramref name="clientId"/>, its <paramref name="clientSecret"/> sealed under <paramref name="sealingKey"/> (see
    /// <see cref="ProviderSecretSealer"/>).
    /// </summary>
    public async Task<Guid> OidcProviderAsync(
        Guid companyId,
        string issuerUri,
        string clientId,
        string clientSecret,
        string sealingKey,
        bool enabled,
        CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO identity_provider (id, company_id, key, kind, display_name, issuer_uri, client_id, client_secret_encrypted, enabled)
            VALUES (@id, @company, @key, 'OIDC', 'Stub issuer', @issuer, @client, @secret, @enabled)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("key", $"stub-{id:N}"),
            ("issuer", issuerUri),
            ("client", clientId),
            ("secret", ProviderSecretSealer.Seal(sealingKey, clientSecret)),
            ("enabled", enabled));
        return id;
    }

    /// <summary>Lets the provider make an account for a person it vouches for who has none.</summary>
    public Task JitProvisioningAsync(Guid companyId, Guid providerId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE identity_provider SET jit_provisioning = true WHERE id = @provider",
            cancellationToken,
            ("provider", providerId));

    /// <summary>A directory provider in <paramref name="companyId"/>, as <paramref name="row"/> describes it.</summary>
    public async Task<Guid> DirectoryProviderAsync(Guid companyId, DirectoryProviderRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO identity_provider (
                id, company_id, key, kind, display_name, issuer_uri, bind_dn, bind_password_encrypted, start_tls,
                user_search_base, user_search_filter, user_id_attribute, email_attribute, display_name_attribute,
                auto_link_verified_email, enabled)
            VALUES (@id, @company, @key, 'LDAP', 'Acme Directory', @url, @bindDn, @bindPassword, @startTls,
                @base, @filter, @idAttribute, @emailAttribute, @nameAttribute, @autoLink, @enabled)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("key", $"dir-{id:N}"),
            ("url", row.Url),
            ("bindDn", row.BindDn),
            ("bindPassword", row.SealedBindPassword),
            ("startTls", row.StartTls),
            ("base", row.UserSearchBase),
            ("filter", row.UserSearchFilter),
            ("idAttribute", row.UserIdAttribute),
            ("emailAttribute", row.EmailAttribute),
            ("nameAttribute", row.DisplayNameAttribute),
            ("autoLink", row.AutoLinkVerifiedEmail),
            ("enabled", row.Enabled));
        return id;
    }

    /// <summary>An administrator switches <paramref name="providerId"/> off.</summary>
    public Task DisableProviderAsync(Guid companyId, Guid providerId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE identity_provider SET enabled = false, updated_at = now() WHERE id = @id",
            cancellationToken,
            ("id", providerId));

    /// <summary><paramref name="userId"/> is <paramref name="subject"/> at <paramref name="providerId"/>.</summary>
    public async Task<Guid> UserIdentityAsync(
        Guid companyId, Guid userId, Guid providerId, string subject, string email, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO user_identity (id, company_id, user_id, provider_id, subject, email_at_link)
            VALUES (@id, @company, @user, @provider, @subject, @email)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("user", userId),
            ("provider", providerId),
            ("subject", subject),
            ("email", email));
        return id;
    }

    /// <summary>
    /// <paramref name="userId"/> linked to <paramref name="subject"/> at a social <paramref name="provider"/> — the row
    /// <c>SocialIdentityService.link</c> leaves. Instance-level: no company.
    /// </summary>
    public Task SocialIdentityAsync(
        Guid userId, SocialProviderKey provider, string subject, string? email, CancellationToken cancellationToken) =>
        ExecuteAsync(
            """
            INSERT INTO user_social_identity (id, user_id, provider, subject, email_at_link, linked_at)
            VALUES (@id, @user, @provider, @subject, @email, now())
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("user", userId),
            ("provider", ProviderName(provider)),
            ("subject", subject),
            ("email", email is null ? DBNull.Value : email));

    /// <summary>
    /// An SSO attempt at <paramref name="providerId"/>, created at <paramref name="createdAt"/>, expiring at
    /// <paramref name="expiresAt"/>, consumed at <paramref name="consumedAt"/> when there is one. Instance-level, as the
    /// flow writes it (ERD §0.1).
    /// </summary>
    public async Task<Guid> SsoLoginAttemptAsync(
        Guid companyId,
        Guid providerId,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        DateTimeOffset? consumedAt,
        CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await ExecuteAsync(
            """
            INSERT INTO sso_login_attempt (
                id, company_id, provider_id, state_hash, code_verifier, nonce, redirect_uri, created_at, expires_at, consumed_at)
            VALUES (@id, @company, @provider, @state, @verifier, @nonce, 'https://tcms.test/api/v1/auth/sso/callback',
                @created, @expires, @consumed)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("provider", providerId),
            ("state", SecretMint.HashOf($"state-{id:N}")),
            ("verifier", $"verifier-{id:N}"),
            ("nonce", $"nonce-{id:N}"),
            ("created", createdAt),
            ("expires", expiresAt),
            ("consumed", consumedAt is { } at ? at : DBNull.Value));
        return id;
    }

    /// <summary>The stored form of a social provider: its upper-case name.</summary>
    public static string ProviderName(SocialProviderKey provider) => provider.ToString().ToUpperInvariant();
}
