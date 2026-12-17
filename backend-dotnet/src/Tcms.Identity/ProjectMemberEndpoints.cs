using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Identity;

/// <summary><c>GET /projects/{projectId}/members</c> — the Java <c>ProjectMemberController</c>; 404 past the project read gate.</summary>
public static class ProjectMemberEndpoints
{
    public static RouteGroupBuilder MapProjectMemberEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId:guid}/members", ListAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, ProjectMembershipService members, CancellationToken cancellationToken) =>
        await members.MembersOfAsync(http.User.UserId(), projectId, cancellationToken) is { } listed
            ? Results.Ok(listed)
            : Results.NotFound();
}
