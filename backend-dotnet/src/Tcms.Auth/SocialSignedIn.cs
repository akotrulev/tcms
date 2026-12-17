namespace Tcms.Auth;

/// <summary>
/// A social sign-in that succeeded — the Java <c>SocialLoginService.SignedIn</c>: the account, the company the session
/// opens in (its default; none when it belongs to none) and the TCMS session token.
/// </summary>
public sealed record SocialSignedIn(Guid UserId, Guid? CompanyId, string SessionToken, DateTimeOffset ExpiresAt);
