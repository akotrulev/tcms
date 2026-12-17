namespace Tcms.Identity.Persistence;

/// <summary>
/// A directory provider's half of <c>identity_provider</c>: where it is and how a person is found in it. Null on an issuer,
/// which <c>ck_identity_provider_shape</c> enforces.
/// </summary>
/// <param name="Url">The directory, <c>ldaps://</c> or <c>ldap://</c> with <paramref name="StartTls"/>.</param>
/// <param name="UserSearchFilter">Contains <c>{0}</c>, where the escaped address is substituted.</param>
/// <param name="UserIdAttribute">The immutable identifier (<c>objectGUID</c>, <c>entryUUID</c>) — never a DN.</param>
public sealed record DirectorySettings(
    string Url,
    string? BindDn,
    byte[]? BindPasswordEncrypted,
    bool StartTls,
    string? UserSearchBase,
    string? UserSearchFilter,
    string? UserIdAttribute,
    string? EmailAttribute,
    string? DisplayNameAttribute);
