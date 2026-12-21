namespace Tcms.Auth;

/// <summary>What a verified assistant credential says: who, in which company, bounded by which <c>api_token</c> row.</summary>
internal sealed record AssistClaims(Guid UserId, Guid CompanyId, Guid TokenId);
