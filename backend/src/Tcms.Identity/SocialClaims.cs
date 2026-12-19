namespace Tcms.Identity;

/// <summary>
/// What a social provider asserted about the person — the Java <c>SocialIdentityService.Claims</c>. The subject is the
/// key; the email is provenance only, never a key.
/// </summary>
public sealed record SocialClaims(string Subject, string? Email, string? DisplayName);
