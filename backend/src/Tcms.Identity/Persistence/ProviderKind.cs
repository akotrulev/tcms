namespace Tcms.Identity.Persistence;

/// <summary><c>identity_provider.kind</c>'s values: a redirect to an issuer, or a bind against a directory.</summary>
public static class ProviderKind
{
    public const string Oidc = "OIDC";

    public const string Ldap = "LDAP";
}
