using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Tcms.Auth.Oidc;

/// <summary>
/// Whether an <c>id_token</c> is one this instance may act on — <strong>the security boundary of the whole flow</strong>,
/// the Java <c>OidcIdTokenVerifier</c>. Everything downstream treats its subject as proven, so each check is load-bearing:
/// the signature (against the issuer's own JWKS), <c>iss</c> (the configured issuer), <c>aud</c> (this client — a token
/// with no audience is refused by the same rule, the Cognito access-token trap), <c>nonce</c> (the attempt's), and the
/// lifetime, read from the injected clock.
/// </summary>
/// <remarks>
/// Keys are cached per <strong>configuration</strong> — issuer, client, JWKS URI — not per provider: a provider is a row an
/// administrator edits, and keyed by id the first callback's keys would keep validating the old configuration. An edit
/// arrives as a key with nothing cached. A token signed by a key not in the cached set refetches the set once, so a rotation
/// is picked up without a restart.
/// </remarks>
internal sealed partial class OidcIdTokenVerifier(IHttpClientFactory http, TimeProvider time, ILogger<OidcIdTokenVerifier> logger)
{
    /// <summary>Spring's <c>JwtTimestampValidator</c> default, which the Java used.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(60);

    private static readonly string[] AsymmetricAlgorithms =
    [
        SecurityAlgorithms.RsaSha256, SecurityAlgorithms.RsaSha384, SecurityAlgorithms.RsaSha512,
        SecurityAlgorithms.RsaSsaPssSha256, SecurityAlgorithms.RsaSsaPssSha384, SecurityAlgorithms.RsaSsaPssSha512,
        SecurityAlgorithms.EcdsaSha256, SecurityAlgorithms.EcdsaSha384, SecurityAlgorithms.EcdsaSha512,
    ];

    private readonly ConcurrentDictionary<VerifierKey, IReadOnlyList<SecurityKey>> keys = new();

    private readonly JsonWebTokenHandler handler = new();

    /// <summary>How many configurations have keys cached — what pins the cache key.</summary>
    internal int CachedConfigurations => keys.Count;

    /// <returns>The verified token, or null for <em>any</em> reason it was not acceptable: one refusal (§6r).</returns>
    public async Task<JsonWebToken?> VerifyAsync(OidcExpectation expected, string? idToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        var key = new VerifierKey(expected.IssuerUri, expected.ClientId, expected.JwksUri);
        var cached = keys.TryGetValue(key, out var held);
        var signingKeys = held ?? await FetchAsync(key, cancellationToken);
        if (signingKeys is null)
        {
            return null;
        }

        var result = await ValidateAsync(signingKeys, expected, idToken);
        if (cached && result.Exception is SecurityTokenSignatureKeyNotFoundException
            && await FetchAsync(key, cancellationToken) is { } refreshed)
        {
            result = await ValidateAsync(refreshed, expected, idToken);
        }

        return Accept(result, expected);
    }

    /// <summary>
    /// The checks proper, over keys somebody else fetched — so a test exercises them over a locally generated key with no
    /// issuer, network or JWKS endpoint.
    /// </summary>
    internal async Task<JsonWebToken?> VerifyWithAsync(IReadOnlyList<SecurityKey> signingKeys, OidcExpectation expected, string? idToken)
    {
        ArgumentNullException.ThrowIfNull(expected);
        return string.IsNullOrWhiteSpace(idToken) ? null : Accept(await ValidateAsync(signingKeys, expected, idToken), expected);
    }

    /// <summary>
    /// Timestamp, issuer and audience — the checks constant for one configuration. Shared with the tests, so they assert
    /// that <em>these</em> parameters refuse a token, not that some correct set would.
    /// </summary>
    internal TokenValidationParameters ParametersFor(IReadOnlyList<SecurityKey> signingKeys, OidcExpectation expected) =>
        new()
        {
            ValidIssuer = expected.IssuerUri,
            ValidateIssuer = true,
            ValidAudience = expected.ClientId,
            ValidateAudience = true,
            IssuerSigningKeys = signingKeys,
            ValidateIssuerSigningKey = false,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidateLifetime = true,
            LifetimeValidator = WithinLifetime,
            ValidAlgorithms = AsymmetricAlgorithms,
        };

    private Task<TokenValidationResult> ValidateAsync(IReadOnlyList<SecurityKey> signingKeys, OidcExpectation expected, string idToken) =>
        handler.ValidateTokenAsync(idToken, ParametersFor(signingKeys, expected));

    private JsonWebToken? Accept(TokenValidationResult result, OidcExpectation expected)
    {
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token)
        {
            LogRefused(logger, expected.LogHandle, result.Exception?.GetType().Name ?? "invalid");
            return null;
        }

        if (!token.TryGetPayloadValue<string>("nonce", out var nonce) || !string.Equals(nonce, expected.Nonce, StringComparison.Ordinal))
        {
            LogWrongNonce(logger, expected.LogHandle);
            return null;
        }

        return token;
    }

    private bool WithinLifetime(DateTime? notBefore, DateTime? expires, SecurityToken token, TokenValidationParameters parameters)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return expires is { } until && now < until + ClockSkew && (notBefore is not { } from || now >= from - ClockSkew);
    }

    private async Task<IReadOnlyList<SecurityKey>?> FetchAsync(VerifierKey key, CancellationToken cancellationToken)
    {
        try
        {
            using var client = http.CreateClient(OidcHttp.ClientName);
            var set = new JsonWebKeySet(await client.GetStringAsync(new Uri(key.JwksUri), cancellationToken));
            IReadOnlyList<SecurityKey> signing = [.. set.GetSigningKeys()];
            keys[key] = signing;
            return signing;
        }
        catch (Exception unreachable) when (OutboundFailure.IsOne(unreachable, cancellationToken))
        {
            LogKeysUnreachable(logger, key.JwksUri, unreachable.GetType().Name);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "id_token from provider {Provider} refused: {Failure}")]
    private static partial void LogRefused(ILogger logger, Guid provider, string failure);

    /// <remarks>
    /// Without this check the token proves only that <em>somebody</em> signed in at that issuer, not that the person
    /// completing this callback did.
    /// </remarks>
    [LoggerMessage(Level = LogLevel.Information, Message = "id_token from provider {Provider} carried the wrong nonce")]
    private static partial void LogWrongNonce(ILogger logger, Guid provider);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Signing keys at {JwksUri} could not be read: {Failure}")]
    private static partial void LogKeysUnreachable(ILogger logger, string jwksUri, string failure);

    private sealed record VerifierKey(string IssuerUri, string ClientId, string JwksUri);
}
