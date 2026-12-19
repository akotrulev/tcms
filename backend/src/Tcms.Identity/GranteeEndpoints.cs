using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Tcms.Identity;

/// <summary><c>GET /permissions/{permission}/grantees</c> — the Java <c>GranteeController</c>: who to ask, readable by any member.</summary>
public static class GranteeEndpoints
{
    public static RouteGroupBuilder MapGranteeEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/permissions/{permission}/grantees", ListAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(string permission, GranteeLookupService grantees, CancellationToken cancellationToken) =>
        Results.Ok(await grantees.GranteesAsync(permission, cancellationToken));
}
