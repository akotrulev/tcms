using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary><c>/releases/{releaseId}</c>'s <c>cut-preview</c>, <c>cut</c> and <c>contents</c> (plan 041).</summary>
public static class ReleaseCutEndpoints
{
    private const string OneRelease = "/releases/{releaseId}";
    private const string MayNotCut = "You do not have permission to cut this project's releases.";
    private const string MayNotRead = "You do not have permission to read this project's releases.";

    public static RouteGroupBuilder MapReleaseCutEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(OneRelease + "/cut-preview", PreviewAsync);
        api.MapPost(OneRelease + "/cut", CutAsync);
        api.MapGet(OneRelease + "/contents", ContentsAsync);
        return api;
    }

    internal static async Task<IResult> PreviewAsync(
        Guid releaseId, HttpContext http, ReleaseCutService cuts, CancellationToken cancellationToken) =>
        Answer(await cuts.PreviewAsync(http.User.UserId(), releaseId, cancellationToken));

    internal static async Task<IResult> CutAsync(
        Guid releaseId, CutBody? body, HttpContext http, ReleaseCutService cuts, CancellationToken cancellationToken) =>
        Answer(await cuts.CutAsync(http.User.UserId(), releaseId, body, cancellationToken));

    internal static async Task<IResult> ContentsAsync(
        Guid releaseId, HttpContext http, ReleaseCutService cuts, CancellationToken cancellationToken) =>
        Answer(await cuts.ContentsAsync(http.User.UserId(), releaseId, cancellationToken));

    internal static IResult Answer(TrackerGate<ReleaseContents> gate) => gate switch
    {
        TrackerGate<ReleaseContents>.Allowed allowed => Results.Ok(allowed.Value),
        TrackerGate<ReleaseContents>.Denied => ProblemResults.Forbidden(MayNotRead),
        _ => Results.NotFound(),
    };

    /// <summary>The one mapping of the preview's and the cut's outcomes.</summary>
    internal static IResult Answer(TrackerGate<CutOutcome> gate) => gate switch
    {
        TrackerGate<CutOutcome>.Allowed allowed => allowed.Value switch
        {
            CutOutcome.Previewed previewed => Results.Ok(previewed.View),
            CutOutcome.Done done => Results.Ok(done.Result),
            CutOutcome.Refused { Release: null } refused => Refusal(refused.Reason),
            CutOutcome.Refused refused => Refusal(refused.Reason).About(refused.Release),
            CutOutcome.Gone => Results.NotFound(),
            CutOutcome.Stale => ProblemResults.Stale("release"),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<CutOutcome>.Denied => ProblemResults.Forbidden(MayNotCut),
        _ => Results.NotFound(),
    };

    private static ProblemResult Refusal(CutDecision reason) => reason switch
    {
        CutDecision.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        CutDecision.NotOpen => ProblemResults.ReleaseNotOpen(),
        CutDecision.Changed => ProblemResults.ReleaseChanged(),
        CutDecision.Empty => ProblemResults.ReleaseEmpty(),
        CutDecision.VersionTaken taken => ProblemResults.ReleaseVersionTaken(taken.Version),
        CutDecision.NeedsUnmet unmet => ProblemResults.ReleaseNeedsUnmet(
            string.Join(", ", unmet.Pairs.Select(pair => $"{pair.Key} needs {pair.NeedsKey}"))),
        _ => throw new InvalidOperationException($"{reason.GetType().Name} has no answer."),
    };
}
