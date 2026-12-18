using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Execution;

/// <summary>A project's configurations — the Java <c>ConfigurationController</c>.</summary>
public static class ConfigurationEndpoints
{
    public static RouteGroupBuilder MapConfigurationEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId:guid}/configurations", ListAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, ConfigurationService configurations, CancellationToken cancellationToken) =>
        await configurations.ListAsync(http.User.UserId(), projectId, cancellationToken) is { } list
            ? Results.Ok(list)
            : Results.NotFound();
}
