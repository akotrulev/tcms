namespace Tcms.Auth.Persistence;

public sealed partial class SocialLoginAttempt
{
    public const string IntentLogin = "LOGIN";

    public const string IntentLink = "LINK";

    /// <summary>
    /// An in-flight social sign-in or link. Two intents share one callback and are told apart by this row, never by the URL;
    /// a LINK is bound to the caller who began it, a LOGIN to nobody.
    /// </summary>
    public static SocialLoginAttempt Begin(
        Guid id, string provider, string intent, Guid? userId, string stateHash, string codeVerifier, string nonce,
        string redirectUri, DateTimeOffset now, DateTimeOffset expiresAt) =>
        new()
        {
            Id = id,
            Provider = provider,
            Intent = intent,
            UserId = userId,
            StateHash = stateHash,
            CodeVerifier = codeVerifier,
            Nonce = nonce,
            RedirectUri = redirectUri,
            CreatedAt = now.UtcDateTime,
            ExpiresAt = expiresAt.UtcDateTime,
        };

    public bool IsUsable(DateTimeOffset now) => ConsumedAt is null && now.UtcDateTime < ExpiresAt;
}
