namespace Tcms.Identity;

/// <summary>Every permission key the instance knows (the <c>permission</c> reference data) — the Java <c>PermissionCatalogue</c>.</summary>
public interface IPermissionCatalogue
{
    IReadOnlyCollection<string> Keys { get; }

    /// <summary>Whether <paramref name="permissionKey"/> is a catalogued key; exact, with case.</summary>
    bool Contains(string permissionKey);
}
