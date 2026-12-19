namespace Tcms.Auth.Oidc;

/// <summary>What an <c>id_token</c> must have been minted for — the Java <c>OidcIdTokenVerifier.Expected</c>.</summary>
/// <param name="LogHandle">The provider, for the log line only.</param>
/// <param name="Nonce">The attempt's own: what binds the token to the request that asked for it.</param>
internal sealed record OidcExpectation(Guid LogHandle, string IssuerUri, string ClientId, string JwksUri, string Nonce);
