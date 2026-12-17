namespace Tcms.IntegrationTests.Harness;

/// <summary>An <c>api_token_lookup</c> row: the token a digest resolves to and the company it targets.</summary>
public sealed record ApiTokenLookupRow(Guid TokenId, Guid CompanyId);
