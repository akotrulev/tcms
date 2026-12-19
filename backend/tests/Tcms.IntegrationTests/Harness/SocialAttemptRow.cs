namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>social_login_attempt</c>, as <see cref="FederationProbe"/> reads it.</summary>
public sealed record SocialAttemptRow(string Provider, string Intent, Guid? UserId, string StateHash, string Nonce);
