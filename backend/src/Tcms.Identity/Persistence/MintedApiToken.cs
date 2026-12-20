namespace Tcms.Identity.Persistence;

/// <summary>A token and its lookup row, made together so neither can be saved without the other.</summary>
public sealed record MintedApiToken(ApiToken Token, ApiTokenLookup Lookup);
