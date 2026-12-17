namespace Tcms.Auth.Oidc;

/// <summary>
/// The one outbound client name every issuer, JWKS and social-provider call uses, so all are bounded by
/// <see cref="OidcOptions.ConnectTimeout"/> and <see cref="OidcOptions.ReadTimeout"/>. A second client built inline is how
/// one of them ends up with no read timeout at all.
/// </summary>
internal static class OidcHttp
{
    public const string ClientName = "Tcms.Auth.Oidc";
}
