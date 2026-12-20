using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Issues;

/// <summary>
/// <c>GET /issues/search</c> — the Java <c>IssueSearchController</c>. No 403: a caller who may read issues nowhere gets <c>[]</c>.
/// </summary>
public static class IssueSearchEndpoints
{
    public static RouteGroupBuilder MapIssueSearchEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/issues/search", SearchAsync);
        return api;
    }

    internal static async Task<IResult> SearchAsync(
        string q, int? limit, HttpContext http, IssueSearchService search, CancellationToken cancellationToken) =>
        Results.Ok(await search.SearchAsync(http.User.UserId(), q, limit, cancellationToken));
}
