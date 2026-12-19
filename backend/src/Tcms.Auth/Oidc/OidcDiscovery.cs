using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Tcms.Auth.Oidc;

/// <summary>
/// Fetches and caches an issuer's <c>openid-configuration</c> — the Java <c>OidcDiscovery</c>. Cached <strong>per
/// issuer</strong>, not per provider (two companies may share a realm), for <see cref="OidcOptions.DiscoveryTtl"/>; a stale
/// entry is <em>not</em> served when the re-fetch fails, or a rotated and briefly unreachable issuer would have signatures
/// checked against keys it retired.
/// </summary>
internal sealed partial class OidcDiscovery(
    IHttpClientFactory http, IOptions<OidcOptions> options, TimeProvider time, ILogger<OidcDiscovery> logger)
{
    private const string WellKnown = "/.well-known/openid-configuration";

    private readonly ConcurrentDictionary<string, CachedDocument> cache = new(StringComparer.Ordinal);

    /// <param name="issuerUri">Must be <c>https</c>: an http issuer hands the <c>jwks_uri</c>, and so every key a signature
    /// is checked against, to anyone on the path.</param>
    /// <returns>The document, or null when the issuer is unreachable, the document incomplete, or it names another issuer.</returns>
    public async Task<OidcDiscoveryDocument?> ForIssuerAsync(string? issuerUri, CancellationToken cancellationToken)
    {
        if (issuerUri is null || !issuerUri.StartsWith("https://", StringComparison.Ordinal))
        {
            return null;
        }

        var issuer = Trimmed(issuerUri);
        if (cache.TryGetValue(issuer, out var cached) && time.GetUtcNow() < cached.StaleAt)
        {
            return cached.Document;
        }

        var document = await FetchAsync(issuer, cancellationToken);
        if (document is not null)
        {
            cache[issuer] = new CachedDocument(document, time.GetUtcNow() + options.Value.DiscoveryTtl);
        }

        return document;
    }

    private async Task<OidcDiscoveryDocument?> FetchAsync(string issuer, CancellationToken cancellationToken)
    {
        OpenIdConnectConfiguration configuration;
        try
        {
            using var client = http.CreateClient(OidcHttp.ClientName);
            using var response = await client.GetAsync(new Uri(issuer + WellKnown), cancellationToken);
            response.EnsureSuccessStatusCode();
            configuration = OpenIdConnectConfiguration.Create(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (Exception unreachable) when (OutboundFailure.IsOne(unreachable, cancellationToken))
        {
            LogUnreachable(logger, issuer, unreachable.GetType().Name);
            return null;
        }

        if (string.IsNullOrWhiteSpace(configuration.Issuer) || string.IsNullOrWhiteSpace(configuration.AuthorizationEndpoint)
            || string.IsNullOrWhiteSpace(configuration.TokenEndpoint) || string.IsNullOrWhiteSpace(configuration.JwksUri))
        {
            LogIncomplete(logger, issuer);
            return null;
        }

        if (!string.Equals(issuer, Trimmed(configuration.Issuer), StringComparison.Ordinal))
        {
            LogImpostor(logger, issuer);
            return null;
        }

        return new OidcDiscoveryDocument(issuer, configuration.AuthorizationEndpoint, configuration.TokenEndpoint, configuration.JwksUri);
    }

    private static string Trimmed(string issuer) => issuer.EndsWith('/') ? issuer[..^1] : issuer;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Discovery for {Issuer} failed: {Failure}")]
    private static partial void LogUnreachable(ILogger logger, string issuer, string failure);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Discovery for {Issuer} answered without the fields the flow needs")]
    private static partial void LogIncomplete(ILogger logger, string issuer);

    /// <remarks>
    /// Refused rather than followed: every <c>iss</c> is checked against this value, so accepting the document's own claim
    /// would let a compromised or mistyped host nominate the identity it is trusted as.
    /// </remarks>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Discovery for {Issuer} declared another issuer")]
    private static partial void LogImpostor(ILogger logger, string issuer);

    private sealed record CachedDocument(OidcDiscoveryDocument Document, DateTimeOffset StaleAt);
}
