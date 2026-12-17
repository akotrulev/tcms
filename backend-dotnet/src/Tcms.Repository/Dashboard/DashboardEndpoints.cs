using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Repository.Dashboard;

/// <summary>One project's dashboard — the Java <c>DashboardController</c>. The gate is the project read gate and nothing else: a caller who may see a project may see its figures.</summary>
public static class DashboardEndpoints
{
    public static RouteGroupBuilder MapDashboardEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId:guid}/dashboard", DashboardAsync);
        return api;
    }

    internal static async Task<IResult> DashboardAsync(
        Guid projectId, HttpContext http, DashboardService dashboard, CancellationToken cancellationToken) =>
        await dashboard.DashboardAsync(http.User.UserId(), projectId, cancellationToken) is { } found
            ? Results.Ok(found)
            : Results.NotFound();
}
