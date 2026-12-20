namespace Tcms.Identity;

internal static class PermissionCatalogueChecks
{
    /// <summary>The Java <c>requireKnown</c>: an unknown key is refused, never answered.</summary>
    /// <exception cref="ArgumentException">The key is not in <paramref name="catalogue"/>.</exception>
    public static void RequireKnown(this IPermissionCatalogue catalogue, string permissionKey)
    {
        if (!catalogue.Contains(permissionKey))
        {
            throw new ArgumentException(
                $"Unknown permission key '{permissionKey}'. It is not in the catalogue, so this check would have silently "
                + "denied forever. Add it to the permission reference data in a migration, to openapi.yaml's PermissionKey "
                + "and to PermissionKeys, or fix the typo.",
                nameof(permissionKey));
        }
    }
}
