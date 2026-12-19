namespace Tcms.Identity;

/// <summary>
/// What a verified external assertion said — the Java <c>FederatedIdentityService.Claims</c>.
/// </summary>
/// <param name="Subject">The issuer's or directory's own identifier: the only stable handle, and the key.</param>
/// <param name="Email">May be absent, may change, may be reassigned to somebody else.</param>
/// <param name="EmailVerified">An issuer that does not say is treated as having verified nothing.</param>
/// <param name="Name">The membership's display name when this sign-in provisions one.</param>
public sealed record FederatedClaims(string? Subject, string? Email, bool EmailVerified, string? Name);
