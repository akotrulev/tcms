using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Tcms.Auth.Oidc;

/// <summary>
/// The back channel of the authorization-code flow: a code out, an <c>id_token</c> back — the Java <c>OidcClient</c>.
/// </summary>
/// <remarks>
/// The client secret travels in the <c>Authorization</c> header (<c>client_secret_basic</c>), not the body a proxy or an
/// issuer is likeliest to log. A provider with no secret is a public client and sends none; PKCE's verifier goes either way.
/// Never retried: an authorization code is single-use.
/// </remarks>
internal sealed partial class OidcClient(IHttpClientFactory http, ILogger<OidcClient> logger)
{
    /// <param name="clientSecret">The plaintext for the length of this call, or null; never logged, returned or quoted.</param>
    /// <param name="redirectUri">Byte-identical to the authorize leg's.</param>
    /// <returns>The <c>id_token</c>, or null when the issuer refused, answered without one, or could not be reached.</returns>
    public async Task<string?> ExchangeAsync(
        string tokenEndpoint, string clientId, string? clientSecret, string code, string redirectUri, string codeVerifier,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(tokenEndpoint))
        {
            Content = new FormUrlEncodedContent(
            [
                new("grant_type", "authorization_code"),
                new("code", code),
                new("redirect_uri", redirectUri),
                new("code_verifier", codeVerifier),
                new("client_id", clientId),
            ]),
        };
        if (!string.IsNullOrWhiteSpace(clientSecret))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", BasicCredential(clientId, clientSecret));
        }

        try
        {
            using var client = http.CreateClient(OidcHttp.ClientName);
            using var response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            if (body.RootElement.ValueKind == JsonValueKind.Object
                && body.RootElement.TryGetProperty("id_token", out var idToken)
                && idToken.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(idToken.GetString()))
            {
                return idToken.GetString();
            }

            LogNoIdToken(logger, tokenEndpoint);
            return null;
        }
        catch (Exception refused) when (OutboundFailure.IsOne(refused, cancellationToken))
        {
            LogFailed(logger, tokenEndpoint, refused.GetType().Name);
            return null;
        }
    }

    /// <summary>Form-encoded before joining (RFC 6749 §2.3.1): identity for most values, required for a <c>+</c> or <c>/</c>.</summary>
    internal static string BasicCredential(string clientId, string clientSecret) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{WebUtility.UrlEncode(clientId)}:{WebUtility.UrlEncode(clientSecret)}"));

    [LoggerMessage(Level = LogLevel.Information, Message = "Token exchange at {TokenEndpoint} answered without an id_token")]
    private static partial void LogNoIdToken(ILogger logger, string tokenEndpoint);

    [LoggerMessage(Level = LogLevel.Information, Message = "Token exchange at {TokenEndpoint} failed: {Failure}")]
    private static partial void LogFailed(ILogger logger, string tokenEndpoint, string failure);
}
