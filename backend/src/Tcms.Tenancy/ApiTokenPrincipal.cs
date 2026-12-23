namespace Tcms.Tenancy;

/// <summary>
/// Which API token is asking, and what it may be capped to — the Java <c>TokenContext.ApiTokenPrincipal</c>.
/// </summary>
/// <param name="TokenId">The <c>api_token</c> row, for auditing and the per-token rate limit.</param>
/// <param name="CompanyId">The company it was issued in and the only one it can reach, resolved from the digest and
/// never from anything the caller said.</param>
/// <param name="OwnerId">The person answerable for it: the caller identity for the whole request.</param>
/// <param name="RoleId">The role the token carries — the cap's first half.</param>
/// <param name="ProjectId">The one project it may reach, or null — the cap's second half, a hard scope.</param>
/// <param name="Purpose">The row's <c>purpose</c>: <c>API</c>, or one of the two in-house assistants' (plan 039). Not
/// defaulted, so no caller can turn an assistant's credential into a person's by leaving it out.</param>
public sealed record ApiTokenPrincipal(
    Guid TokenId, Guid CompanyId, Guid OwnerId, Guid RoleId, Guid? ProjectId, string Purpose);
