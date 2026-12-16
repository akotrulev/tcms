namespace Tcms.IntegrationTests.Harness;

/// <summary>A role's two RLS-relevant attributes, from <c>pg_roles</c>.</summary>
public sealed record RoleAttributes(bool IsSuperuser, bool BypassesRls);
