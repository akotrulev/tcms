using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Tcms.Identity;

public static class PermissionEndpoints
{
    /// <summary>
    /// Lets the endpoint run only for a caller holding <paramref name="permission"/> — a catalogue key, never a role name
    /// (CLAUDE.md "Tenancy"). See <see cref="PermissionEndpointFilter"/> for which question is asked.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="permission"/> is not in the catalogue: a typo here would
    /// refuse everybody, so it fails at mapping, not at the first request.</exception>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (!PermissionCatalogue.Default.Contains(permission))
        {
            throw new ArgumentException($"'{permission}' is not a permission in the catalogue.", nameof(permission));
        }

        return builder.AddEndpointFilter(new PermissionEndpointFilter(permission));
    }
}
