using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>/releases/{releaseId}/readiness</c> and <c>/projects/{projectId}/roadmap</c> — the Java <c>ReadinessController</c>. Both are
/// <c>project:contribute</c>, and a refusal is a 403: the caller can see the project.
/// </summary>
public static class ReadinessEndpoints
{
    private const string MayNotRead = "You do not have permission to read this project's releases.";

    public static RouteGroupBuilder MapReadinessEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/releases/{releaseId}/readiness", ReadinessAsync);
        api.MapGet("/projects/{projectId}/roadmap", RoadmapAsync);
        return api;
    }

    internal static async Task<IResult> ReadinessAsync(
        Guid releaseId, HttpContext http, IReadinessService readiness, CancellationToken cancellationToken) =>
        Answer(await readiness.ReadinessAsync(http.User.UserId(), releaseId, cancellationToken));

    internal static async Task<IResult> RoadmapAsync(
        Guid projectId, HttpContext http, RoadmapService roadmap, CancellationToken cancellationToken) =>
        Answer(await roadmap.RoadmapAsync(http.User.UserId(), projectId, cancellationToken));

    private static IResult Answer<T>(TrackerGate<T> gate) => gate switch
    {
        TrackerGate<T>.Allowed allowed => Results.Ok(allowed.Value),
        TrackerGate<T>.Denied => ProblemResults.Forbidden(MayNotRead),
        _ => Results.NotFound(),
    };
}
