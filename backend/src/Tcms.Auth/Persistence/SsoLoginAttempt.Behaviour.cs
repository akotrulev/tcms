namespace Tcms.Auth.Persistence;

public sealed partial class SsoLoginAttempt
{
    /// <summary>
    /// An in-flight sign-in. <paramref name="stateHash"/> is the state's digest, never the state; the verifier is held
    /// server-side for the attempt's life rather than in a cookie, which would put a confidential client's PKCE secret in
    /// the browser.
    /// </summary>
    public static SsoLoginAttempt Begin(
        Guid id, Guid companyId, Guid providerId, string stateHash, string codeVerifier, string nonce, string redirectUri,
        DateTimeOffset now, DateTimeOffset expiresAt) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProviderId = providerId,
            StateHash = stateHash,
            CodeVerifier = codeVerifier,
            Nonce = nonce,
            RedirectUri = redirectUri,
            CreatedAt = now.UtcDateTime,
            ExpiresAt = expiresAt.UtcDateTime,
        };

    public bool IsUsable(DateTimeOffset now) => ConsumedAt is null && now.UtcDateTime < ExpiresAt;
}
