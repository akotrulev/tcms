namespace Tcms.Project;

/// <summary>
/// A permission and the scope it must be held at — the Java <c>ProjectService.RequiredPermission</c>. Asking a COMPANY key
/// at project scope is the "held anywhere in this company" shortcut the roles spec §A3 rejects.
/// </summary>
internal sealed record RequiredPermission(string Key, RequiredPermission.Where Scope)
{
    public enum Where
    {
        Project,
        Company,
    }

    public static RequiredPermission OnProject(string key) => new(key, Where.Project);

    public static RequiredPermission InCompany(string key) => new(key, Where.Company);
}
