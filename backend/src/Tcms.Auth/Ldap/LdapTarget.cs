namespace Tcms.Auth.Ldap;

/// <summary>
/// One directory, as a provider row configures it, with the service password already opened — the Java
/// <c>LdapDirectory.Target</c>. Held for one sign-in, never logged.
/// </summary>
internal sealed record LdapTarget(
    string Url,
    bool StartTls,
    string? BindDn,
    string? BindPassword,
    string UserSearchBase,
    string UserSearchFilter,
    string UserIdAttribute,
    string? EmailAttribute,
    string? DisplayNameAttribute);
