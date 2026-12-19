using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Agent;

/// <summary><c>GET /issues/{key}/agent-context</c> — the Java <c>AgentContextController</c>.</summary>
public static class AgentContextEndpoints
{
    public static RouteGroupBuilder MapAgentContextEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/issues/{key}/agent-context", GetAsync);
        return api;
    }

    internal static async Task<IResult> GetAsync(
        string key, HttpContext http, AgentContextService context, CancellationToken cancellationToken) =>
        await context.ContextAsync(http.User.UserId(), key, cancellationToken) is { } view
            ? Results.Ok(view)
            : Results.NotFound();
}
