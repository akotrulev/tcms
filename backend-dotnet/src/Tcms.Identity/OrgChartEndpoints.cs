using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Identity;

/// <summary><c>GET /org-chart</c> — the Java <c>OrgChartController</c>. Gated on nothing a member lacks; the redaction is the service's.</summary>
public static class OrgChartEndpoints
{
    public static RouteGroupBuilder MapOrgChartEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/org-chart", ChartAsync);
        return api;
    }

    internal static async Task<IResult> ChartAsync(HttpContext http, OrgChartService chart, CancellationToken cancellationToken) =>
        Results.Ok(await chart.ChartForAsync(http.User.UserId(), cancellationToken));
}
