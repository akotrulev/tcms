using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Repository.Cases;

/// <summary>The tags in use in a project — the Java <c>TagController</c>.</summary>
public static class TagEndpoints
{
    public static RouteGroupBuilder MapTagEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId:guid}/tags", TagsInUseAsync);
        return api;
    }

    internal static async Task<IResult> TagsInUseAsync(Guid projectId, HttpContext http, TagService tags, CancellationToken cancellationToken) =>
        await tags.FindTagsInUseAsync(http.User.UserId(), projectId, cancellationToken) is { } usage
            ? Results.Ok(usage)
            : Results.NotFound();
}
