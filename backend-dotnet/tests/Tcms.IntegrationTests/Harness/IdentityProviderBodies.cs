using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The provider bodies the Java <c>IdentityProviderEndpointTest</c> sent, as builders: a valid OIDC registration and a
/// valid directory registration (Active Directory's attribute names), each changed with <c>with { … }</c>.
/// </summary>
public static class IdentityProviderBodies
{
    public const string Issuer = "https://issuer.acme.test/realms/acme";
    public const string ClientSecret = "s3cret-nothing-may-echo";
    public const string BindPassword = "s3rvice-nothing-may-echo";

    public static IdentityProviderBodyDto Oidc { get; } = new()
    {
        Key = "acme-sso",
        Kind = "OIDC",
        DisplayName = "Acme Corporate SSO",
        IssuerUri = Issuer,
        ClientId = "tcms",
        ClientSecret = ClientSecret,
    };

    public static IdentityProviderBodyDto Directory { get; } = new()
    {
        Key = "acme-directory",
        Kind = "LDAP",
        DisplayName = "Acme Directory",
        IssuerUri = "ldaps://dc.acme.test:636",
        BindDn = "cn=service,dc=acme,dc=test",
        BindPassword = BindPassword,
        StartTls = false,
        UserSearchBase = "ou=people,dc=acme,dc=test",
        UserSearchFilter = "(|(userPrincipalName={0})(mail={0}))",
        UserIdAttribute = "objectGUID",
        EmailAttribute = "mail",
        DisplayNameAttribute = "displayName",
    };
}
