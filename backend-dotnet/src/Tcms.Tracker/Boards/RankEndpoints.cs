using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary><c>PUT /issues/{key}/rank</c> — the Java <c>RankController</c>. The same neighbour sent twice lands in the same place.</summary>
public static class RankEndpoints
{
    public static RouteGroupBuilder MapRankEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPut("/issues/{key}/rank", RankAsync);
        return api;
    }

    internal static async Task<IResult> RankAsync(
        string key, RankInput input, HttpContext http, IRankService ranks, CancellationToken cancellationToken) =>
        Answer(await ranks.PlaceAsync(http.User.UserId(), key, input, cancellationToken));

    internal static IResult Answer(TrackerGate<RankOutcome> gate) => gate switch
    {
        TrackerGate<RankOutcome>.Allowed allowed => Answer(allowed.Value),
        TrackerGate<RankOutcome>.Denied =>
            ProblemResults.Forbidden("You do not have permission to reorder this project's backlog."),
        _ => Results.NotFound(),
    };

    private static IResult Answer(RankOutcome outcome) => outcome switch
    {
        RankOutcome.Placed placed => Results.Ok(placed.Result),
        RankOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        RankOutcome.Stale => ProblemResults.Stale("issue"),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
    };
}
