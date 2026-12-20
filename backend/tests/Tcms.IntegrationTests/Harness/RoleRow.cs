namespace Tcms.IntegrationTests.Harness;

/// <summary>One built-in role as the catalogue defines it.</summary>
public sealed record RoleRow(Guid Id, string Name, string Scope)
{
    /// <summary>The name as an address part: <c>Company Admin</c> → <c>company-admin</c>.</summary>
    public string ShortName => Name.ToLowerInvariant().Replace(' ', '-');
}
