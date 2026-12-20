namespace Tcms.Auth;

/// <summary>What a verified session token says: who, in which company (none for an account with no membership), at which epoch.</summary>
internal sealed record SessionClaims(Guid UserId, Guid? CompanyId, int PermissionVersion);
