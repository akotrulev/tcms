using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Work;

/// <summary>
/// <c>GET /board</c> — the Java <c>BoardController</c>. One operation for the three boards: they differ only in which cards
/// are kept. A request naming no board, or two, is refused rather than narrowed to one the caller did not ask for.
/// </summary>
public static class BoardEndpoints
{
    public static RouteGroupBuilder MapBoardEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/board", GetAsync);
        return api;
    }

    private static async Task<IResult> GetAsync(
        Guid? projectId, Guid? teamId, bool? mine, HttpContext http, BoardService boards, CancellationToken cancellationToken)
    {
        var userId = http.User.UserId();
        if (teamId is { } team)
        {
            if (mine is true)
            {
                return ProblemResults.BadRequest(
                    "Choose one board",
                    "Ask for a team's board with teamId, or your own work with mine=true — not both. Add projectId to either "
                    + "one to narrow it to a single project.");
            }

            return await boards.TeamBoardAsync(userId, team, projectId, cancellationToken) is { } teamCards
                ? Results.Ok(teamCards)
                : Results.NotFound();
        }

        if (projectId is { } project)
        {
            return await boards.ProjectBoardAsync(userId, project, mine is true, cancellationToken) is { } cards
                ? Results.Ok(cards)
                : Results.NotFound();
        }

        return mine is true
            ? Results.Ok(await boards.PersonalBoardAsync(userId, cancellationToken))
            : ProblemResults.BadRequest(
                "Choose a board",
                "Ask for a project's board with projectId, or your own work across every project with mine=true.");
    }
}
