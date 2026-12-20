using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Boards;

/// <summary>
/// <c>GET /projects/{projectId}/backlog</c> — the Java <c>BacklogController</c>. The project's, not a board's: the same list
/// whichever board is open.
/// </summary>
public static class BacklogEndpoints
{
    public static RouteGroupBuilder MapBacklogEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId}/backlog", BacklogAsync);
        return api;
    }

    internal static async Task<IResult> BacklogAsync(
        Guid projectId,
        [AsParameters] BacklogParameters query,
        HttpContext http,
        IBoardCardService cards,
        CancellationToken cancellationToken)
    {
        var (filter, errors) = BoardFilters.Parse(query);
        if (errors is not null)
        {
            return ProblemResults.BadRequest(errors);
        }

        return await cards.BacklogAsync(http.User.UserId(), projectId, filter, cancellationToken) is { } rows
            ? Results.Ok(rows)
            : Results.NotFound();
    }
}
