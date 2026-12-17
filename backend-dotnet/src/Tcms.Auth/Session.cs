namespace Tcms.Auth;

/// <summary>A minted session token and the moment it stops being accepted (the Java <c>SessionTokens.Session</c>).</summary>
public sealed record Session(string Token, DateTimeOffset ExpiresAt);
