namespace Tcms.IntegrationTests.Harness;

/// <summary>An <c>api_token</c> row's two lifetime columns as stored, read past the API's view of them.</summary>
public sealed record ApiTokenRow(DateTimeOffset? ExpiresAt, DateTimeOffset? RevokedAt);
