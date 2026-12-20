using System.Globalization;

namespace Tcms.Auth.Oidc;

/// <summary>Where the browser legs send it: the authorize URL and the SPA landings.</summary>
internal static class FlowUrls
{
    public const string OidcScope = "openid email profile";

    /// <summary>One destination and one opaque marker for every cause, so the URL cannot be read as a reason.</summary>
    public static string Failure(OidcOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return $"{options.SpaCallback}#error=sso_failed";
    }

    /// <summary>
    /// The session in the <strong>fragment</strong>, never the query string: a fragment reaches no server, access log or
    /// <c>Referer</c>, and a query string would put a live credential in all three.
    /// </summary>
    public static string Landing(OidcOptions options, Session session)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(session);
        var expiresAt = session.ExpiresAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        return $"{options.SpaCallback}#token={Encode(session.Token)}&expiresAt={Encode(expiresAt)}";
    }

    /// <summary>An authorization-code request with <c>state</c>, <c>nonce</c> and an S256 challenge.</summary>
    public static string OidcAuthorize(string endpoint, string clientId, string redirectUri, string state, string nonce, string verifier) =>
        $"{endpoint}?response_type=code&client_id={Encode(clientId)}&redirect_uri={Encode(redirectUri)}"
        + $"&scope={Encode(OidcScope)}&state={Encode(state)}&nonce={Encode(nonce)}"
        + $"&code_challenge={Encode(FlowSecrets.ChallengeFor(verifier))}&code_challenge_method=S256";

    public static string Encode(string value) => Uri.EscapeDataString(value);
}
