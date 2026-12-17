using Tcms.Http.Contract;
using IdentityProvider = Tcms.Identity.Persistence.IdentityProvider;

namespace Tcms.Identity;

/// <summary>
/// A provider as an administrator sees it. <strong>Neither credential is on any read path</strong>:
/// <c>clientSecretSet</c> and <c>bindPasswordSet</c> say whether one is stored, which is all a "leave blank to keep" form
/// needs.
/// </summary>
internal static class IdentityProviderViews
{
    public static Http.Contract.IdentityProvider Of(IdentityProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return new Http.Contract.IdentityProvider(
            provider.AutoLinkVerifiedEmail,
            provider.BindDn,
            provider.BindPasswordEncrypted is not null,
            provider.ClientId,
            provider.ClientSecretEncrypted is not null,
            Utc(provider.CreatedAt),
            provider.DisplayName,
            provider.DisplayNameAttribute,
            provider.EmailAttribute,
            provider.Enabled,
            provider.GroupClaim,
            provider.Id,
            provider.IssuerUri,
            provider.JitProvisioning,
            provider.Key,
            provider.IsDirectory ? IdentityProviderKind.LDAP : IdentityProviderKind.OIDC,
            provider.StartTls,
            Utc(provider.UpdatedAt),
            provider.UserIdAttribute,
            provider.UserSearchBase,
            provider.UserSearchFilter);
    }

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
