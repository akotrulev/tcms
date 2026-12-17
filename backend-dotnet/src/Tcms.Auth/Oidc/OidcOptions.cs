namespace Tcms.Auth.Oidc;

/// <summary>
/// How this instance talks to an external issuer, and where the browser goes after — the Java <c>OidcProperties</c>, from
/// <c>Tcms:Auth:Oidc</c> (its defaults are the Java <c>application.yml</c>'s). Every bound limits something a client's own
/// administrator chose: the URL a request blocks on was typed outside this deployment.
/// </summary>
public sealed class OidcOptions
{
    public const string SectionName = "Tcms:Auth:Oidc";

    /// <summary>Where the SPA's origin is read from: the invitation link's, which is the SPA's public origin.</summary>
    public const string SpaBaseUrlKey = "Tcms:Invitation:BaseUrl";

    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>The one that matters: an issuer that accepts and never answers would hold a request until the host's limit.</summary>
    public TimeSpan ReadTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How long a fetched <c>openid-configuration</c> is reused — not zero, not forever (a rotated <c>jwks_uri</c>).</summary>
    public TimeSpan DiscoveryTtl { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>How long an in-flight sign-in stays resolvable: the seconds between the redirect and the callback.</summary>
    public TimeSpan AttemptValidity { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// <strong>This API's</strong> public origin, which the <c>redirect_uri</c> is built from — never the request's
    /// <c>Host</c>, which a caller supplies and which behind the proxy is only ever the container's.
    /// </summary>
    public Uri ApiBaseUrl { get; set; } = new("http://localhost:8080");

    /// <summary>The SPA's public origin, from <see cref="SpaBaseUrlKey"/>.</summary>
    public Uri SpaBaseUrl { get; set; } = new("http://localhost:5173");

    /// <summary>Where the browser lands on the SPA, carrying the outcome in the fragment.</summary>
    public string SpaCallbackPath { get; set; } = "/sso/callback";

    /// <summary>
    /// The one <c>redirect_uri</c> the SSO flow sends — byte-identical on the authorize leg and the exchange, because the
    /// issuer compares them.
    /// </summary>
    public string RedirectUri => $"{Origin(ApiBaseUrl)}/api/v1/auth/sso/callback";

    /// <summary>The social flow's: a different callback, because its attempts live in a different table.</summary>
    public string SocialRedirectUri => $"{Origin(ApiBaseUrl)}/api/v1/auth/social/callback";

    /// <summary>The SPA callback the landings hang their fragment on.</summary>
    public string SpaCallback => $"{Origin(SpaBaseUrl)}{SpaCallbackPath}";

    private static string Origin(Uri uri) => uri.ToString().TrimEnd('/');
}
