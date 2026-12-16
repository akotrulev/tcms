namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>user_social_identity</c>, as <see cref="FederationProbe"/> reads it.</summary>
public sealed record SocialIdentityRow(Guid UserId, string Provider, string Subject, string? EmailAtLink, DateTimeOffset? LastLoginAt);
