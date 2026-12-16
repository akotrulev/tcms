namespace Tcms.IntegrationTests.Harness;

/// <summary>A member seeded to hold <paramref name="Role"/> at the role's own scope.</summary>
public sealed record RolePersona(RoleRow Role, Guid UserId);
