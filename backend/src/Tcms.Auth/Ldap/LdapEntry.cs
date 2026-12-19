namespace Tcms.Auth.Ldap;

/// <summary>The person a bind proved: the DN it bound as, the stable subject, and what the directory says about them.</summary>
internal sealed record LdapEntry(string Dn, string Subject, string? Email, string? DisplayName);
