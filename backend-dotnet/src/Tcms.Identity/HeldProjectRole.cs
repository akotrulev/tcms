namespace Tcms.Identity;

/// <summary>One project-role grant that reaches a person, directly or through a team.</summary>
/// <param name="ProjectId">The project the grant names, or null for a company-wide grant of a PROJECT-scope role.</param>
public sealed record HeldProjectRole(Guid UserId, Guid? ProjectId, string RoleName);
