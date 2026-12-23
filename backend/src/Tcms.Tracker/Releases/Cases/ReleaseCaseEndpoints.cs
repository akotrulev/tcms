using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Releases.Cases;

/// <summary><c>/releases/{releaseId}/issues/{key}/cases</c> (plan 047): an issue's linked cases and their results.</summary>
public static class ReleaseCaseEndpoints
{
    private const string MayNotRead = "You do not have permission to read this project's releases.";

    public static RouteGroupBuilder MapReleaseCaseEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/releases/{releaseId}/issues/{key}/cases", ReadAsync);
        return api;
    }

    internal static async Task<IResult> ReadAsync(
        Guid releaseId, string key, HttpContext http, ReleaseCaseService cases, CancellationToken cancellationToken) =>
        Answer(await cases.ReadAsync(http.User.UserId(), releaseId, key, cancellationToken));

    internal static IResult Answer(TrackerGate<ReleaseCaseRead> gate) => gate switch
    {
        TrackerGate<ReleaseCaseRead>.Allowed allowed => allowed.Value switch
        {
            ReleaseCaseRead.Found found => Results.Ok(found.Cases),
            ReleaseCaseRead.NotCut => ProblemResults.ReleaseNotCut(),
            ReleaseCaseRead.NotAReleaseIssue => ProblemResults.NotAReleaseIssue(),
            ReleaseCaseRead.NotFound => Results.NotFound(),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<ReleaseCaseRead>.Denied => ProblemResults.Forbidden(MayNotRead),
        _ => Results.NotFound(),
    };
}
