using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Auth.Oidc;

namespace Tcms.Auth.Social;

/// <summary>
/// GitHub's OAuth back channel — the Java <c>GithubUserClient</c>. GitHub is not an OIDC issuer: no <c>id_token</c>, no
/// JWKS. What proves the person is this server's own exchange of the code, with the client secret, over TLS to GitHub,
/// followed by a read of <c>/user</c> with the token that exchange returned. Nothing the browser carried is trusted.
/// </summary>
internal sealed partial class GithubUserClient(IHttpClientFactory http, IOptions<SocialOptions> options, ILogger<GithubUserClient> logger)
{
    private static readonly MediaTypeWithQualityHeaderValue Json = new("application/json");

    private GithubOptions Settings => options.Value.Github;

    /// <returns>The person, or null when the code was refused, GitHub unreachable, or <c>/user</c> unreadable.</returns>
    public async Task<GithubIdentity?> IdentityForAsync(
        string clientId, string clientSecret, string code, string redirectUri, CancellationToken cancellationToken)
    {
        var accessToken = await ExchangeAsync(clientId, clientSecret, code, redirectUri, cancellationToken);
        return accessToken is null ? null : await FetchUserAsync(accessToken, cancellationToken);
    }

    private async Task<string?> ExchangeAsync(
        string clientId, string clientSecret, string code, string redirectUri, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Under(Settings.WebBaseUrl, "/login/oauth/access_token"))
        {
            Content = new FormUrlEncodedContent(
            [
                new("client_id", clientId),
                new("client_secret", clientSecret),
                new("code", code),
                new("redirect_uri", redirectUri),
            ]),
        };
        request.Headers.Accept.Add(Json);
        using var body = await ReadAsync(request, cancellationToken);
        if (body?.RootElement is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty("access_token", out var token)
            && token.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(token.GetString()))
        {
            return token.GetString();
        }

        LogExchangeRefused(logger);
        return null;
    }

    private async Task<GithubIdentity?> FetchUserAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var user = await GetAsync("/user", accessToken, cancellationToken);
        if (user?.RootElement is not { ValueKind: JsonValueKind.Object } root || SubjectOf(root) is not { } subject)
        {
            LogNoUser(logger);
            return null;
        }

        var name = Text(root, "name") is { } named && !string.IsNullOrWhiteSpace(named) ? named : Text(root, "login");
        var (email, verified) = await PrimaryEmailAsync(accessToken, cancellationToken);
        return new GithubIdentity(subject, name, email, verified);
    }

    /// <summary>
    /// Best effort: the primary address and whether GitHub verified it. A failure here signs the person in without an
    /// address rather than refusing them — the subject, not the address, is the key.
    /// </summary>
    private async Task<(string? Email, bool Verified)> PrimaryEmailAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var emails = await GetAsync("/user/emails", accessToken, cancellationToken);
        if (emails?.RootElement is not { ValueKind: JsonValueKind.Array } rows)
        {
            return (null, false);
        }

        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind == JsonValueKind.Object && IsTrue(row, "primary") && Text(row, "email") is { } address)
            {
                return (address, IsTrue(row, "verified"));
            }
        }

        return (null, false);
    }

    private async Task<JsonDocument?> GetAsync(string path, string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Under(Settings.ApiBaseUrl, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(Json);
        return await ReadAsync(request, cancellationToken);
    }

    private async Task<JsonDocument?> ReadAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var client = http.CreateClient(OidcHttp.ClientName);
            using var response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        }
        catch (Exception failure) when (OutboundFailure.IsOne(failure, cancellationToken))
        {
            LogCallFailed(logger, request.RequestUri?.AbsolutePath ?? string.Empty, failure.GetType().Name);
            return null;
        }
    }

    /// <summary>GitHub's id is a number; rendered as its JSON text, as the Java's <c>String.valueOf</c> did.</summary>
    private static string? SubjectOf(JsonElement user) =>
        user.TryGetProperty("id", out var id)
            ? id.ValueKind switch
            {
                JsonValueKind.Number => id.GetRawText(),
                JsonValueKind.String when !string.IsNullOrWhiteSpace(id.GetString()) => id.GetString(),
                _ => null,
            }
            : null;

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool IsTrue(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    private static Uri Under(Uri baseUrl, string path) => new($"{baseUrl.ToString().TrimEnd('/')}{path}");

    [LoggerMessage(Level = LogLevel.Information, Message = "GitHub token exchange refused")]
    private static partial void LogExchangeRefused(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "GitHub /user answered without an id; refusing")]
    private static partial void LogNoUser(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "GitHub call to {Path} failed: {Failure}")]
    private static partial void LogCallFailed(ILogger logger, string path, string failure);
}
