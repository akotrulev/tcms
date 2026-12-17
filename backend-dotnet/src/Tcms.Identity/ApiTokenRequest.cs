namespace Tcms.Identity;

/// <summary>
/// <c>POST /api-tokens</c>'s body, and what <see cref="AssistantService"/> mints through — the Java <c>ApiTokenIssueRequest</c>.
/// Read with a nullable <see cref="RoleId"/>: the contract's <c>ApiTokenInput</c> has a non-nullable one, so a missing role
/// would bind as the empty id rather than as "choose a role".
/// </summary>
internal sealed record ApiTokenRequest(string? Name, Guid? RoleId, Guid? ProjectId, DateTimeOffset? ExpiresAt);
