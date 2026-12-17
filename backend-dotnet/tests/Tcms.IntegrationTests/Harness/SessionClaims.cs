namespace Tcms.IntegrationTests.Harness;

/// <summary>The claims of a session token, as <see cref="SessionTokenForger"/> signs them.</summary>
public sealed record SessionClaims(
    string Issuer,
    Guid UserId,
    Guid CompanyId,
    int PermissionVersion,
    Guid TokenId,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt);
