namespace Tcms.Identity.Persistence;

public sealed partial class IdentityProvider
{
    public bool IsDirectory => Kind == ProviderKind.Ldap;

    /// <summary>
    /// Registers an issuer <strong>disabled</strong>, whatever the caller intends: configuring an authority and making it
    /// a live sign-in route are two acts, and the second is <see cref="ApplyEdit"/>.
    /// </summary>
    /// <param name="companyId">The open company, never a request value.</param>
    public static IdentityProvider RegisterIssuer(
        Guid id,
        Guid companyId,
        string key,
        string displayName,
        string issuerUri,
        string clientId,
        byte[]? clientSecretEncrypted,
        Guid createdBy,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            Key = key,
            Kind = ProviderKind.Oidc,
            DisplayName = displayName,
            IssuerUri = issuerUri,
            ClientId = clientId,
            ClientSecretEncrypted = clientSecretEncrypted,
            CreatedAt = now.UtcDateTime,
            CreatedBy = createdBy,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = createdBy,
        };

    /// <summary>Registers a directory, disabled, for <see cref="RegisterIssuer"/>'s reason.</summary>
    public static IdentityProvider RegisterDirectory(
        Guid id,
        Guid companyId,
        string key,
        string displayName,
        DirectorySettings directory,
        Guid createdBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(directory);
        return new IdentityProvider
        {
            Id = id,
            CompanyId = companyId,
            Key = key,
            Kind = ProviderKind.Ldap,
            DisplayName = displayName,
            IssuerUri = directory.Url,
            BindDn = directory.BindDn,
            BindPasswordEncrypted = directory.BindPasswordEncrypted,
            StartTls = directory.StartTls,
            UserSearchBase = directory.UserSearchBase,
            UserSearchFilter = directory.UserSearchFilter,
            UserIdAttribute = directory.UserIdAttribute,
            EmailAttribute = directory.EmailAttribute,
            DisplayNameAttribute = directory.DisplayNameAttribute,
            CreatedAt = now.UtcDateTime,
            CreatedBy = createdBy,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = createdBy,
        };
    }

    /// <summary>
    /// Applies a whole validated edit — one mutator for one PUT, so a half-applied configuration can never sit behind a
    /// 200. A null <see cref="ProviderEdit.ClientSecretEncrypted"/> or <see cref="ProviderEdit.BindPasswordEncrypted"/>
    /// <em>keeps</em> the stored one: no read path echoes either, so a caller has nothing to resend.
    /// </summary>
    public void ApplyEdit(ProviderEdit edit, Guid editedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(edit);
        DisplayName = edit.DisplayName;
        IssuerUri = edit.IssuerUri;
        ClientId = edit.ClientId;
        ClientSecretEncrypted = edit.ClientSecretEncrypted ?? ClientSecretEncrypted;
        BindDn = edit.Directory.BindDn;
        BindPasswordEncrypted = edit.Directory.BindPasswordEncrypted ?? BindPasswordEncrypted;
        StartTls = edit.Directory.StartTls;
        UserSearchBase = edit.Directory.UserSearchBase;
        UserSearchFilter = edit.Directory.UserSearchFilter;
        UserIdAttribute = edit.Directory.UserIdAttribute;
        EmailAttribute = edit.Directory.EmailAttribute;
        DisplayNameAttribute = edit.Directory.DisplayNameAttribute;
        JitProvisioning = edit.JitProvisioning;
        AutoLinkVerifiedEmail = edit.AutoLinkVerifiedEmail;
        GroupClaim = edit.GroupClaim;
        Enabled = edit.Enabled;
        UpdatedBy = editedBy;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
