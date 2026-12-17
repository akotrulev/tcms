using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Repository.Cases;

/// <summary>
/// <c>GET /cases/search</c> — the Java <c>CrossProjectSearchController</c>. Bounded on purpose: it refuses a request that names
/// nothing to look for (<c>400</c>, not an empty page: nothing failed to resolve) and a text of one character, since
/// <c>LIKE '%r%'</c> over a whole company is the unbounded read wearing a filter.
/// </summary>
public static class CrossProjectSearchEndpoints
{
    public static RouteGroupBuilder MapCrossProjectSearchEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/cases/search", SearchAsync);
        return api;
    }

    internal static async Task<IResult> SearchAsync(
        [AsParameters] CaseSearchParameters parameters, HttpContext http, CrossProjectSearchService search, CancellationToken cancellationToken)
    {
        var request = parameters.ToQuery();
        if (!request.IsBounded)
        {
            return ProblemResults.BadRequest(
                "Name something to search for",
                "Search by text with q, by owner with ownerId, or by tag. There is no search that is every case in every project.");
        }

        if (request.QueryTooShort)
        {
            return ProblemResults.BadRequest(
                "Search for at least two characters",
                $"q needs {CrossProjectSearchQuery.MinQuery} characters or more. A case key such as TC-412 is always enough on its own.");
        }

        return Results.Ok(await search.SearchAsync(http.User.UserId(), request, cancellationToken));
    }
}
