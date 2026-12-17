namespace Tcms.Auth.Oidc;

/// <summary>
/// The four fields of an issuer's <c>openid-configuration</c> the flow uses; the other thirty describe capabilities it
/// never exercises. <see cref="Issuer"/> is compared with the configured issuer, never trusted.
/// </summary>
internal sealed record OidcDiscoveryDocument(string Issuer, string AuthorizationEndpoint, string TokenEndpoint, string JwksUri);
