using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// What a Company Admin submits to register or edit a provider — the Java <c>IdentityProviderInput</c>, every member
/// optional so validation, not binding, answers for a missing one. <see cref="Key"/> and <see cref="Kind"/> are read at
/// registration only. A null <see cref="ClientSecret"/> or <see cref="BindPassword"/> keeps the stored one.
/// </summary>
internal sealed record IdentityProviderBody(
    string? Key,
    IdentityProviderKind? Kind,
    string? DisplayName,
    string? IssuerUri,
    string? ClientId,
    string? ClientSecret,
    string? BindDn,
    string? BindPassword,
    bool? StartTls,
    string? UserSearchBase,
    string? UserSearchFilter,
    string? UserIdAttribute,
    string? EmailAttribute,
    string? DisplayNameAttribute,
    bool? JitProvisioning,
    bool? AutoLinkVerifiedEmail,
    string? GroupClaim,
    bool? Enabled)
{
    public bool IsDirectory => Kind == IdentityProviderKind.LDAP;
}
